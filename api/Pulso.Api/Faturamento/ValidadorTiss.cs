using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;

namespace Pulso.Api.Faturamento;

/// <summary>
/// Valida o XML da guia contra os esquemas oficiais do Padrão TISS 4.03.00 (pasta Faturamento/Tiss,
/// copiados do Componente de Comunicação publicado pela ANS). Os esquemas são carregados uma vez só.
/// </summary>
public class ValidadorTiss
{
    public const string Namespace = "http://www.ans.gov.br/padroes/tiss/schemas";
    private readonly XmlSchemaSet _esquemas;

    public ValidadorTiss()
    {
        var pasta = Path.Combine(AppContext.BaseDirectory, "Faturamento", "Tiss");
        var configuracao = new XmlReaderSettings
        {
            // O esquema de assinatura do W3C usa um DTD interno; os arquivos são locais e confiáveis.
            DtdProcessing = DtdProcessing.Parse,
            XmlResolver = new SoArquivosLocais(),
        };

        _esquemas = new XmlSchemaSet { XmlResolver = new SoArquivosLocais() };
        using var leitor = XmlReader.Create(Path.Combine(pasta, "tissV4_03_00.xsd"), configuracao);
        _esquemas.Add(Namespace, leitor);
        _esquemas.Compile();
    }

    /// <summary>Devolve a lista de erros. Vazia = XML válido.</summary>
    public List<string> Validar(XDocument xml)
    {
        var erros = new List<string>();
        xml.Validate(_esquemas, (_, e) => erros.Add(e.Message));
        return erros;
    }

    /// <summary>Lê só arquivos do disco; nunca baixa nada da internet (como o DTD citado no esquema do W3C).</summary>
    private class SoArquivosLocais : XmlUrlResolver
    {
        public override object? GetEntity(Uri absoluteUri, string? role, Type? ofObjectToReturn) =>
            absoluteUri.IsFile ? base.GetEntity(absoluteUri, role, ofObjectToReturn) : new MemoryStream();
    }
}
