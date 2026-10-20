using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;

namespace Pulso.Api.Faturamento;

/// <summary>Tudo o que a guia de consulta precisa, já resolvido a partir do banco.</summary>
public record DadosGuia(
    int Numero,
    DateTimeOffset GeradaEm,          // no fuso da clínica
    string RegistroAnsOperadora,
    string Carteirinha,
    string CnpjClinica,
    string Cnes,
    string NomeProfissional,
    string Conselho,                  // sigla: CRM, COREN...
    string NumeroConselho,
    string UfConselho,                // sigla: SP, MG...
    string Cbo,
    DateOnly DataAtendimento,
    bool PrimeiraConsulta,
    string CodigoProcedimento,
    decimal Valor,
    string? Observacao);

/// <summary>
/// Monta a mensagem TISS 4.03.00 de envio de lote com uma guia de consulta.
/// Os nomes dos elementos seguem o esquema oficial da ANS (tissGuiasV4_03_00.xsd).
/// </summary>
public static class GuiaTiss
{
    public const string Versao = "4.03.00";
    private static readonly XNamespace Ans = ValidadorTiss.Namespace;

    // Tabelas de domínio do TISS usadas aqui.
    private const string TabelaTuss = "22";            // TUSS: procedimentos e eventos em saúde
    private const string RegimeAmbulatorial = "01";
    private const string NaoAcidente = "9";

    private static readonly Dictionary<string, string> CodigosConselho = new()
    {
        ["CRESS"] = "01", ["COREN"] = "02", ["CRF"] = "03", ["CRFA"] = "04",
        ["CREFITO"] = "05", ["CRM"] = "06", ["CRN"] = "07", ["CRO"] = "08",
    };

    // O TISS usa o código IBGE do estado, não a sigla.
    private static readonly Dictionary<string, string> CodigosUf = new()
    {
        ["RO"] = "11", ["AC"] = "12", ["AM"] = "13", ["RR"] = "14", ["PA"] = "15", ["AP"] = "16", ["TO"] = "17",
        ["MA"] = "21", ["PI"] = "22", ["CE"] = "23", ["RN"] = "24", ["PB"] = "25", ["PE"] = "26", ["AL"] = "27",
        ["SE"] = "28", ["BA"] = "29", ["MG"] = "31", ["ES"] = "32", ["RJ"] = "33", ["SP"] = "35", ["PR"] = "41",
        ["SC"] = "42", ["RS"] = "43", ["MS"] = "50", ["MT"] = "51", ["GO"] = "52", ["DF"] = "53",
    };

    public static XDocument Gerar(DadosGuia d)
    {
        var numero = d.Numero.ToString(CultureInfo.InvariantCulture);

        var cabecalho = new XElement(Ans + "cabecalho",
            new XElement(Ans + "identificacaoTransacao",
                new XElement(Ans + "tipoTransacao", "ENVIO_LOTE_GUIAS"),
                new XElement(Ans + "sequencialTransacao", numero),
                new XElement(Ans + "dataRegistroTransacao", d.GeradaEm.ToString("yyyy-MM-dd")),
                new XElement(Ans + "horaRegistroTransacao", d.GeradaEm.ToString("HH:mm:ss"))),
            new XElement(Ans + "origem",
                new XElement(Ans + "identificacaoPrestador",
                    new XElement(Ans + "CNPJ", d.CnpjClinica))),
            new XElement(Ans + "destino",
                new XElement(Ans + "registroANS", d.RegistroAnsOperadora)),
            new XElement(Ans + "Padrao", Versao));

        var guia = new XElement(Ans + "guiaConsulta",
            new XElement(Ans + "cabecalhoConsulta",
                new XElement(Ans + "registroANS", d.RegistroAnsOperadora),
                new XElement(Ans + "numeroGuiaPrestador", numero)),
            new XElement(Ans + "dadosBeneficiario",
                new XElement(Ans + "numeroCarteira", d.Carteirinha),
                new XElement(Ans + "atendimentoRN", "N")),
            new XElement(Ans + "contratadoExecutante",
                new XElement(Ans + "cnpjContratado", d.CnpjClinica),
                new XElement(Ans + "CNES", d.Cnes)),
            new XElement(Ans + "profissionalExecutante",
                new XElement(Ans + "nomeProfissional", Cortar(d.NomeProfissional, 70)),
                new XElement(Ans + "conselhoProfissional", CodigosConselho.GetValueOrDefault(d.Conselho, "06")),
                new XElement(Ans + "numeroConselhoProfissional", d.NumeroConselho),
                new XElement(Ans + "UF", CodigosUf.GetValueOrDefault(d.UfConselho, "35")),
                new XElement(Ans + "CBOS", d.Cbo)),
            new XElement(Ans + "indicacaoAcidente", NaoAcidente),
            new XElement(Ans + "dadosAtendimento",
                new XElement(Ans + "regimeAtendimento", RegimeAmbulatorial),
                new XElement(Ans + "dataAtendimento", d.DataAtendimento.ToString("yyyy-MM-dd")),
                new XElement(Ans + "tipoConsulta", d.PrimeiraConsulta ? "1" : "2"),   // 1 = primeira, 2 = seguimento
                new XElement(Ans + "procedimento",
                    new XElement(Ans + "codigoTabela", TabelaTuss),
                    new XElement(Ans + "codigoProcedimento", d.CodigoProcedimento),
                    new XElement(Ans + "valorProcedimento", d.Valor.ToString("0.00", CultureInfo.InvariantCulture)))),
            string.IsNullOrWhiteSpace(d.Observacao) ? null : new XElement(Ans + "observacao", Cortar(d.Observacao, 500)));

        var corpo = new XElement(Ans + "prestadorParaOperadora",
            new XElement(Ans + "loteGuias",
                new XElement(Ans + "numeroLote", numero),
                new XElement(Ans + "guiasTISS", guia)));

        var mensagem = new XElement(Ans + "mensagemTISS",
            new XAttribute(XNamespace.Xmlns + "ans", Ans.NamespaceName),
            cabecalho,
            corpo,
            new XElement(Ans + "epilogo", new XElement(Ans + "hash", Hash(cabecalho, corpo))));

        return new XDocument(new XDeclaration("1.0", "ISO-8859-1", null), mensagem);
    }

    /// <summary>
    /// Hash do epílogo: MD5 do conteúdo de todos os campos da mensagem (cabeçalho e corpo),
    /// na ordem em que aparecem, em ISO-8859-1. A operadora recalcula para conferir que nada mudou.
    /// </summary>
    public static string Hash(params XElement[] partes)
    {
        var conteudo = string.Concat(partes.SelectMany(p => p.DescendantNodes().OfType<XText>()).Select(t => t.Value));
        var bytes = MD5.HashData(Encoding.Latin1.GetBytes(conteudo));
        return Convert.ToHexStringLower(bytes);
    }

    /// <summary>Texto do XML com a declaração ISO-8859-1, pronto para gravar ou baixar.</summary>
    public static string ParaTexto(XDocument xml) => $"{xml.Declaration}{Environment.NewLine}{xml}";

    private static string Cortar(string texto, int maximo) => texto.Length <= maximo ? texto : texto[..maximo];
}
