using System.Net.Http.Json;
using Pulso.Api.Agenda;

namespace Pulso.Tests;

/// <summary>A API subindo às 21:00, com o expediente do dia já encerrado.</summary>
public class PulsoApiFactoryNoite : PulsoApiFactory
{
    protected override DateTimeOffset Relogio => new(2030, 3, 4, 21, 0, 0, TimeSpan.FromHours(-3));
}

/// <summary>
/// Quem abre a demo depois do expediente também vê o dia cheio: atendidos e dois na fila.
/// </summary>
public class DemoNoiteTests(PulsoApiFactoryNoite api) : IClassFixture<PulsoApiFactoryNoite>
{
    [Fact]
    public async Task Demo_aberta_a_noite_mostra_o_dia_com_atendidos_e_fila()
    {
        var recepcao = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var hoje = (await recepcao.GetFromJsonAsync<List<AgendamentoDto>>("/agenda/consultas?data=2030-03-04"))!;

        Assert.Equal(8, hoje.Count(c => c.Status == nameof(StatusAgendamento.Atendido)));
        Assert.Equal(2, hoje.Count(c => c.Status == nameof(StatusAgendamento.Chegou)));
    }

    [Fact]
    public async Task Fila_da_demo_e_do_profissional_com_login_e_de_convenio()
    {
        // Quem entra como Profissional consegue chamar, finalizar e ver a guia TISS sair, a qualquer hora.
        var recepcao = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var fila = (await recepcao.GetFromJsonAsync<List<AgendamentoDto>>("/agenda/consultas?data=2030-03-04"))!
            .Where(c => c.Status == nameof(StatusAgendamento.Chegou)).ToList();

        Assert.Equal(2, fila.Count);
        Assert.All(fila, c => Assert.Equal("Dr. Paulo Prado", c.Profissional));
        Assert.All(fila, c => Assert.NotEqual("Particular", c.Convenio));
    }

    [Fact]
    public async Task Faturamento_da_demo_ja_abre_com_guias_dos_atendidos_de_convenio()
    {
        var recepcao = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var guias = await recepcao.GetFromJsonAsync<List<System.Text.Json.JsonElement>>("/guias");

        Assert.NotEmpty(guias!);
    }
}
