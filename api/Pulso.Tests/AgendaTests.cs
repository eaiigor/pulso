using System.Net;
using System.Net.Http.Json;
using Pulso.Api.Agenda;
using Pulso.Api.Pacientes;
using Pulso.Api.Profissionais;

namespace Pulso.Tests;

/// <summary>
/// O relógio dos testes está em 04/03/2030 às 09:05. Os testes que marcam consultas usam
/// 06/03/2030, que começa vazio (os dados de demonstração só ocupam hoje e amanhã).
/// </summary>
public class AgendaTests(PulsoApiFactory api) : IClassFixture<PulsoApiFactory>
{
    private static readonly TimeSpan Brasilia = TimeSpan.FromHours(-3);
    private static DateTimeOffset Dia6(int hora, int minuto = 0) => new(2030, 3, 6, hora, minuto, 0, Brasilia);

    [Fact]
    public async Task Agenda_do_dia_lista_todos_os_horarios_do_expediente()
    {
        var cliente = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var (_, profissional) = await Cadastros(cliente);

        var horarios = await cliente.GetFromJsonAsync<List<Horario>>($"/agenda?data=2030-03-04&profissionalId={profissional}");

        Assert.Equal(20, horarios!.Count);                 // 08:00 às 17:30, de 30 em 30 minutos
        Assert.Equal("08:00", horarios[0].Hora);
        Assert.Equal("17:30", horarios[^1].Hora);
        Assert.True(horarios[0].Passou);                   // 08:00 já passou às 09:05
        Assert.False(horarios[^1].Passou);
        Assert.Contains(horarios, h => h.Agendamento is not null);   // consultas de demonstração
    }

    [Fact]
    public async Task Marca_consulta_e_o_horario_fica_ocupado()
    {
        var cliente = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var (paciente, profissional) = await Cadastros(cliente);

        var resposta = await cliente.PostAsJsonAsync("/agenda", new MarcarConsulta(paciente, profissional, Dia6(8), "Primeira consulta"));
        var horarios = await cliente.GetFromJsonAsync<List<Horario>>($"/agenda?data=2030-03-06&profissionalId={profissional}");

        Assert.Equal(HttpStatusCode.Created, resposta.StatusCode);
        var oito = horarios!.Single(h => h.Hora == "08:00");
        Assert.Equal(paciente, oito.Agendamento!.PacienteId);
        Assert.Equal("Primeira consulta", oito.Agendamento.Observacao);
    }

    [Fact]
    public async Task Nao_marca_duas_consultas_no_mesmo_horario_do_profissional()
    {
        var cliente = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var pacientes = await Pacientes(cliente);
        var (_, profissional) = await Cadastros(cliente);

        await cliente.PostAsJsonAsync("/agenda", new MarcarConsulta(pacientes[0], profissional, Dia6(9), null));
        var segunda = await cliente.PostAsJsonAsync("/agenda", new MarcarConsulta(pacientes[1], profissional, Dia6(9), null));

        Assert.Equal(HttpStatusCode.Conflict, segunda.StatusCode);
        Assert.Contains("ocupado", await segunda.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Paciente_nao_fica_em_dois_lugares_ao_mesmo_tempo()
    {
        var cliente = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var paciente = (await Pacientes(cliente))[2];
        var profissionais = await Profissionais(cliente);

        await cliente.PostAsJsonAsync("/agenda", new MarcarConsulta(paciente, profissionais[0], Dia6(9, 30), null));
        var outra = await cliente.PostAsJsonAsync("/agenda", new MarcarConsulta(paciente, profissionais[1], Dia6(9, 30), null));

        Assert.Equal(HttpStatusCode.Conflict, outra.StatusCode);
    }

    [Theory]
    [InlineData(7, 0)]     // antes de abrir
    [InlineData(18, 0)]    // depois de fechar
    [InlineData(10, 15)]   // fora do intervalo de 30 minutos
    public async Task Recusa_horario_fora_do_expediente_ou_quebrado(int hora, int minuto)
    {
        var cliente = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var (paciente, profissional) = await Cadastros(cliente);

        var resposta = await cliente.PostAsJsonAsync("/agenda", new MarcarConsulta(paciente, profissional, Dia6(hora, minuto), null));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Recusa_horario_que_ja_passou()
    {
        var cliente = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var (paciente, profissional) = await Cadastros(cliente);
        var hojeOitoEMeia = new DateTimeOffset(2030, 3, 4, 8, 30, 0, Brasilia);

        var resposta = await cliente.PostAsJsonAsync("/agenda", new MarcarConsulta(paciente, profissional, hojeOitoEMeia, null));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
        Assert.Contains("já passou", await resposta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Cancelar_libera_o_horario()
    {
        var cliente = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var pacientes = await Pacientes(cliente);
        var (_, profissional) = await Cadastros(cliente);

        var marcada = await (await cliente.PostAsJsonAsync("/agenda", new MarcarConsulta(pacientes[3], profissional, Dia6(11), null)))
            .Content.ReadFromJsonAsync<AgendamentoDto>();
        var cancelada = await cliente.PostAsync($"/agenda/{marcada!.Id}/cancelar", null);
        var nova = await cliente.PostAsJsonAsync("/agenda", new MarcarConsulta(pacientes[4], profissional, Dia6(11), null));

        Assert.Equal(HttpStatusCode.OK, cancelada.StatusCode);
        Assert.Equal(HttpStatusCode.Created, nova.StatusCode);
    }

    [Fact]
    public async Task Remarcar_muda_o_horario()
    {
        var cliente = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var pacientes = await Pacientes(cliente);
        var (_, profissional) = await Cadastros(cliente);

        var marcada = await (await cliente.PostAsJsonAsync("/agenda", new MarcarConsulta(pacientes[5], profissional, Dia6(14), null)))
            .Content.ReadFromJsonAsync<AgendamentoDto>();
        var resposta = await cliente.PostAsJsonAsync($"/agenda/{marcada!.Id}/remarcar", new Remarcar(Dia6(15, 30)));
        var remarcada = await resposta.Content.ReadFromJsonAsync<AgendamentoDto>();

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("15:30", remarcada!.Hora);
    }

    [Fact]
    public async Task Profissional_ve_a_agenda_mas_nao_marca()
    {
        var cliente = await api.ClienteLogadoAsync("medico@pulso.demo");
        var (paciente, profissional) = await Cadastros(cliente);

        var agenda = await cliente.GetAsync($"/agenda?data=2030-03-06&profissionalId={profissional}");
        var marcar = await cliente.PostAsJsonAsync("/agenda", new MarcarConsulta(paciente, profissional, Dia6(16), null));

        Assert.Equal(HttpStatusCode.OK, agenda.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, marcar.StatusCode);
    }

    [Fact]
    public async Task Consultas_de_hoje_aparecem_para_a_tela_inicial()
    {
        var cliente = await api.ClienteLogadoAsync("recepcao@pulso.demo");

        var consultas = await cliente.GetFromJsonAsync<List<AgendamentoDto>>("/agenda/consultas");

        Assert.NotEmpty(consultas!);
        Assert.All(consultas!, c => Assert.Equal(new DateOnly(2030, 3, 4), DateOnly.FromDateTime(c.Inicio.DateTime)));
    }

    private static async Task<(Guid Paciente, Guid Profissional)> Cadastros(HttpClient cliente) =>
        ((await Pacientes(cliente))[0], (await Profissionais(cliente))[0]);

    private static async Task<List<Guid>> Pacientes(HttpClient cliente) =>
        (await cliente.GetFromJsonAsync<List<PacienteResumo>>("/pacientes"))!.Select(p => p.Id).ToList();

    private static async Task<List<Guid>> Profissionais(HttpClient cliente) =>
        (await cliente.GetFromJsonAsync<List<ProfissionalDto>>("/profissionais"))!.Select(p => p.Id).ToList();
}
