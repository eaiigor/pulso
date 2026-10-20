using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Xml.Linq;
using Pulso.Api.Agenda;
using Pulso.Api.Atendimento;
using Pulso.Api.Faturamento;
using Pulso.Api.Pacientes;
using Pulso.Api.Profissionais;

namespace Pulso.Tests;

/// <summary>
/// Atendimento e guia TISS. Relógio em 04/03/2030 09:05. Os testes marcam as próprias consultas
/// com o Dr. Paulo nos horários "e meia" de hoje, que os dados de demonstração deixam livres.
/// </summary>
public class FaturamentoTests(PulsoApiFactory api) : IClassFixture<PulsoApiFactory>
{
    private static readonly XNamespace Ans = ValidadorTiss.Namespace;

    [Fact]
    public async Task Finalizar_paciente_de_convenio_gera_guia_tiss_valida()
    {
        var consulta = await ColocarEmAtendimento("Carlos Eduardo Lima", 9, 30);   // convênio Saúde Mais
        var medico = await api.ClienteLogadoAsync("medico@pulso.demo");

        var resposta = await medico.PostAsJsonAsync($"/agenda/{consulta.Id}/finalizar", new Finalizar("Paciente bem. Retorno em 30 dias."));
        var finalizado = await resposta.Content.ReadFromJsonAsync<Finalizado>();
        var xml = await BaixarXml(finalizado!.NumeroGuia!.Value);

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("Atendido", finalizado.Consulta.Status);
        Assert.Empty(new ValidadorTiss().Validar(xml));                       // passa nos esquemas oficiais da ANS
        Assert.Equal("999901", Valor(xml, "registroANS"));                      // operadora Saúde Mais
        Assert.Equal("4.03.00", Valor(xml, "Padrao"));
        Assert.Equal("1", Valor(xml, "tipoConsulta"));                          // primeira consulta com o Dr. Paulo
        Assert.Equal("10101012", Valor(xml, "codigoProcedimento"));
        Assert.Equal("150.00", Valor(xml, "valorProcedimento"));
        Assert.Equal("35", Valor(xml, "UF"));                                   // SP no código IBGE
        Assert.Equal("225125", Valor(xml, "CBOS"));
    }

    [Fact]
    public async Task Segunda_consulta_com_o_mesmo_profissional_sai_como_seguimento()
    {
        var medico = await api.ClienteLogadoAsync("medico@pulso.demo");
        var primeira = await ColocarEmAtendimento("Marcos Vinícius Alves", 10, 30);
        await medico.PostAsJsonAsync($"/agenda/{primeira.Id}/finalizar", new Finalizar("Primeira consulta."));
        var segunda = await ColocarEmAtendimento("Marcos Vinícius Alves", 11, 30);

        var finalizado = await (await medico.PostAsJsonAsync($"/agenda/{segunda.Id}/finalizar", new Finalizar("Retorno.")))
            .Content.ReadFromJsonAsync<Finalizado>();
        var xml = await BaixarXml(finalizado!.NumeroGuia!.Value);

        Assert.Equal("2", Valor(xml, "tipoConsulta"));
    }

    [Fact]
    public async Task Hash_do_epilogo_confere_com_o_conteudo()
    {
        var medico = await api.ClienteLogadoAsync("medico@pulso.demo");
        var consulta = await ColocarEmAtendimento("Helena Costa", 12, 30);
        var finalizado = await (await medico.PostAsJsonAsync($"/agenda/{consulta.Id}/finalizar", new Finalizar("Ok.")))
            .Content.ReadFromJsonAsync<Finalizado>();

        var xml = await BaixarXml(finalizado!.NumeroGuia!.Value);
        var raiz = xml.Root!;

        var esperado = GuiaTiss.Hash(raiz.Element(Ans + "cabecalho")!, raiz.Element(Ans + "prestadorParaOperadora")!);
        Assert.Equal(esperado, Valor(xml, "hash"));
        Assert.Equal(32, esperado.Length);   // MD5 em hexadecimal
    }

    [Fact]
    public async Task Paciente_particular_nao_gera_guia()
    {
        var medico = await api.ClienteLogadoAsync("medico@pulso.demo");
        var consulta = await ColocarEmAtendimento("Gustavo Martins", 13, 30);   // Particular

        var finalizado = await (await medico.PostAsJsonAsync($"/agenda/{consulta.Id}/finalizar", new Finalizar("Ok.")))
            .Content.ReadFromJsonAsync<Finalizado>();

        Assert.Equal("Atendido", finalizado!.Consulta.Status);
        Assert.Null(finalizado.NumeroGuia);
    }

    [Fact]
    public async Task Convenio_sem_carteirinha_nao_finaliza()
    {
        var recepcao = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var saudeMais = (await recepcao.GetFromJsonAsync<List<ConvenioDto>>("/convenios"))!.First(c => c.Nome == "Saúde Mais");
        await recepcao.PostAsJsonAsync("/pacientes",
            new PacienteEntrada("Sem Carteirinha", "13579246828", new DateOnly(1980, 1, 1), "11999990000", null, saudeMais.Id, null, null));
        var consulta = await ColocarEmAtendimento("Sem Carteirinha", 14, 30);
        var medico = await api.ClienteLogadoAsync("medico@pulso.demo");

        var resposta = await medico.PostAsJsonAsync($"/agenda/{consulta.Id}/finalizar", new Finalizar("Ok."));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Contains("carteirinha", await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task So_o_profissional_da_consulta_finaliza_e_uma_vez_so()
    {
        var consulta = await ColocarEmAtendimento("Fernanda Souza", 15, 30);
        var recepcao = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var medico = await api.ClienteLogadoAsync("medico@pulso.demo");

        var pelaRecepcao = await recepcao.PostAsJsonAsync($"/agenda/{consulta.Id}/finalizar", new Finalizar("Não pode."));
        var semAnotacao = await medico.PostAsJsonAsync($"/agenda/{consulta.Id}/finalizar", new Finalizar(""));
        var primeira = await medico.PostAsJsonAsync($"/agenda/{consulta.Id}/finalizar", new Finalizar("Ok."));
        var segunda = await medico.PostAsJsonAsync($"/agenda/{consulta.Id}/finalizar", new Finalizar("Mudando a anotação."));

        Assert.Equal(HttpStatusCode.Forbidden, pelaRecepcao.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, semAnotacao.StatusCode);
        Assert.Equal(HttpStatusCode.OK, primeira.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, segunda.StatusCode);   // anotação finalizada não muda
    }

    [Fact]
    public async Task Profissional_nao_ve_o_faturamento()
    {
        var medico = await api.ClienteLogadoAsync("medico@pulso.demo");

        var resposta = await medico.GetAsync("/guias");

        Assert.Equal(HttpStatusCode.Forbidden, resposta.StatusCode);
    }

    [Fact]
    public void Validador_recusa_guia_fora_do_padrao()
    {
        var dados = new DadosGuia(1, new DateTimeOffset(2030, 3, 4, 10, 0, 0, TimeSpan.FromHours(-3)), "999901", "123456",
            "11222333000181", "9999999", "Dr. Teste", "CRM", "123", "SP", "225125",
            new DateOnly(2030, 3, 4), true, "10101012", 150m, null);
        var valida = GuiaTiss.Gerar(dados);
        var invalida = GuiaTiss.Gerar(dados with { RegistroAnsOperadora = "12" });   // registro ANS tem 6 dígitos

        Assert.Empty(new ValidadorTiss().Validar(valida));
        Assert.NotEmpty(new ValidadorTiss().Validar(invalida));
    }

    /// <summary>Marca uma consulta hoje com o Dr. Paulo, faz check-in e chama: pronta para finalizar.</summary>
    private async Task<AgendamentoDto> ColocarEmAtendimento(string paciente, int hora, int minuto)
    {
        var recepcao = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var pacienteId = (await recepcao.GetFromJsonAsync<List<PacienteResumo>>($"/pacientes?busca={Uri.EscapeDataString(paciente)}"))!.First().Id;
        var paulo = (await recepcao.GetFromJsonAsync<List<ProfissionalDto>>("/profissionais"))!.First(p => p.Nome == "Dr. Paulo Prado").Id;
        var inicio = new DateTimeOffset(2030, 3, 4, hora, minuto, 0, TimeSpan.FromHours(-3));

        var marcada = await recepcao.PostAsJsonAsync("/agenda", new MarcarConsulta(pacienteId, paulo, inicio, null));
        marcada.EnsureSuccessStatusCode();
        var consulta = (await marcada.Content.ReadFromJsonAsync<AgendamentoDto>())!;
        (await recepcao.PostAsync($"/agenda/{consulta.Id}/checkin", null)).EnsureSuccessStatusCode();
        (await recepcao.PostAsync($"/agenda/{consulta.Id}/chamar", null)).EnsureSuccessStatusCode();
        return consulta;
    }

    private async Task<XDocument> BaixarXml(int numeroGuia)
    {
        var recepcao = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var guia = (await recepcao.GetFromJsonAsync<List<GuiaDto>>("/guias"))!.Single(g => g.Numero == numeroGuia);
        var bytes = await recepcao.GetByteArrayAsync($"/guias/{guia.Id}/xml");
        return XDocument.Parse(Encoding.Latin1.GetString(bytes));
    }

    private static string Valor(XDocument xml, string elemento) => xml.Descendants(Ans + elemento).First().Value;
}
