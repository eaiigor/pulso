using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Pulso.Api.Acesso;
using Pulso.Api.Agenda;
using Pulso.Api.Atendimento;

namespace Pulso.Tests;

/// <summary>
/// Relógio em 04/03/2030 09:05. Os dados de demonstração marcam hoje das 08:00 às 17:00 de hora em hora
/// (as das 08:00 e 09:00 já na fila), alternando entre os dois profissionais, e algumas amanhã.
/// </summary>
public class AtendimentoTests(PulsoApiFactory api) : IClassFixture<PulsoApiFactory>
{
    [Fact]
    public async Task Demo_abre_o_dia_com_pacientes_ja_esperando_na_fila()
    {
        var recepcao = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var hoje = (await recepcao.GetFromJsonAsync<List<AgendamentoDto>>("/agenda/consultas?data=2030-03-04"))!;

        // 08:00 e 09:00 já passaram às 09:05: os pacientes chegaram e esperam. Das 10:00 em diante, marcadas.
        Assert.All(hoje.Where(c => c.Hora is "08:00" or "09:00"), c => Assert.NotNull(c.ChegouEm));
        Assert.Equal(2, hoje.Count(c => c.Hora is "08:00" or "09:00"));
        Assert.Contains(hoje, c => c.Hora == "17:00");
    }

    [Fact]
    public async Task Check_in_de_consulta_de_hoje_coloca_o_paciente_na_fila()
    {
        var recepcao = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var consulta = await ProximaMarcada(recepcao);

        var resposta = await recepcao.PostAsync($"/agenda/{consulta.Id}/checkin", null);
        var depois = await resposta.Content.ReadFromJsonAsync<AgendamentoDto>();

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("Chegou", depois!.Status);
        Assert.NotNull(depois.ChegouEm);
    }

    [Fact]
    public async Task Check_in_so_vale_no_dia_da_consulta()
    {
        var recepcao = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var amanha = (await recepcao.GetFromJsonAsync<List<AgendamentoDto>>("/agenda/consultas?data=2030-03-05"))!.First();

        var resposta = await recepcao.PostAsync($"/agenda/{amanha.Id}/checkin", null);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Nao_chama_quem_ainda_nao_fez_check_in()
    {
        var recepcao = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var consulta = await ProximaMarcada(recepcao);

        var resposta = await recepcao.PostAsync($"/agenda/{consulta.Id}/chamar", null);

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Chamada_aparece_no_painel_publico_so_com_nome_curto()
    {
        var recepcao = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var consulta = await ProximaMarcada(recepcao);
        await recepcao.PostAsync($"/agenda/{consulta.Id}/checkin", null);
        await recepcao.PostAsync($"/agenda/{consulta.Id}/chamar", null);

        var semLogin = api.CreateClient();
        var painel = await semLogin.GetFromJsonAsync<PainelDto>("/painel");

        Assert.Equal(Painel.NomeCurto(consulta.Paciente), painel!.Atual!.Paciente);
        Assert.NotEqual(consulta.Paciente, painel.Atual.Paciente);   // nunca o nome completo
        Assert.StartsWith("Consultório", painel.Atual.Sala);
        Assert.Equal("09:05", painel.Atual.Hora);
    }

    [Fact]
    public async Task Profissional_so_chama_os_proprios_pacientes()
    {
        var recepcao = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var medico = await api.ClienteLogadoAsync("medico@pulso.demo");
        var eu = await medico.GetFromJsonAsync<UsuarioLogado>("/auth/me");

        // Marca às 09:30 de hoje uma consulta para cada profissional, com pacientes diferentes.
        var profissionais = (await recepcao.GetFromJsonAsync<List<Pulso.Api.Profissionais.ProfissionalDto>>("/profissionais"))!;
        var pacientes = (await recepcao.GetFromJsonAsync<List<Pulso.Api.Pacientes.PacienteResumo>>("/pacientes"))!;
        var nove30 = new DateTimeOffset(2030, 3, 4, 9, 30, 0, TimeSpan.FromHours(-3));
        var outroId = profissionais.First(p => p.Id != eu!.ProfissionalId).Id;

        var minha = await (await recepcao.PostAsJsonAsync("/agenda", new MarcarConsulta(pacientes[6].Id, eu!.ProfissionalId!.Value, nove30, null)))
            .Content.ReadFromJsonAsync<AgendamentoDto>();
        var deOutro = await (await recepcao.PostAsJsonAsync("/agenda", new MarcarConsulta(pacientes[7].Id, outroId, nove30, null)))
            .Content.ReadFromJsonAsync<AgendamentoDto>();
        await recepcao.PostAsync($"/agenda/{minha!.Id}/checkin", null);
        await recepcao.PostAsync($"/agenda/{deOutro!.Id}/checkin", null);

        var chamarMinha = await medico.PostAsync($"/agenda/{minha.Id}/chamar", null);
        var chamarDeOutro = await medico.PostAsync($"/agenda/{deOutro.Id}/chamar", null);

        Assert.Equal(HttpStatusCode.OK, chamarMinha.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, chamarDeOutro.StatusCode);
    }

    [Fact]
    public async Task Depois_do_check_in_nao_cancela_nem_remarca()
    {
        var recepcao = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var consulta = await ProximaMarcada(recepcao);
        await recepcao.PostAsync($"/agenda/{consulta.Id}/checkin", null);

        var cancelar = await recepcao.PostAsync($"/agenda/{consulta.Id}/cancelar", null);

        Assert.Equal(HttpStatusCode.BadRequest, cancelar.StatusCode);
    }

    [Fact]
    public async Task Painel_recebe_a_chamada_em_tempo_real()
    {
        var recepcao = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var consulta = await ProximaMarcada(recepcao);
        await recepcao.PostAsync($"/agenda/{consulta.Id}/checkin", null);

        var recebida = new TaskCompletionSource<Chamada>();
        await using var conexao = new HubConnectionBuilder()
            .WithUrl(new Uri(api.Server.BaseAddress, "/hubs/painel"), o =>
            {
                o.HttpMessageHandlerFactory = _ => api.Server.CreateHandler();
                o.Transports = HttpTransportType.LongPolling;
            })
            .Build();
        conexao.On<Chamada>("chamada", c => recebida.TrySetResult(c));
        await conexao.StartAsync();

        await recepcao.PostAsync($"/agenda/{consulta.Id}/chamar", null);
        var chamada = await recebida.Task.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(Painel.NomeCurto(consulta.Paciente), chamada.Paciente);
    }

    [Theory]
    [InlineData("Beatriz Andrade", "Beatriz A.")]
    [InlineData("João Pedro Ribeiro", "João R.")]
    [InlineData("Cher", "Cher")]
    public void Nome_curto_mostra_primeiro_nome_e_inicial_do_sobrenome(string nome, string esperado) =>
        Assert.Equal(esperado, Painel.NomeCurto(nome));

    /// <summary>Próxima consulta de hoje que ainda não teve check-in (cada teste pega uma diferente).</summary>
    private static async Task<AgendamentoDto> ProximaMarcada(HttpClient cliente) =>
        (await cliente.GetFromJsonAsync<List<AgendamentoDto>>("/fila"))!.First(c => c.Status == "Marcado");
}
