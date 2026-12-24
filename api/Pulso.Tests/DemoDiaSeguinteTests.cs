using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Pulso.Api.Agenda;
using Pulso.Api.Shared;

namespace Pulso.Tests;

/// <summary>Fábrica própria: o teste avança o relógio, e isso não pode mexer nos outros testes.</summary>
public class PulsoApiFactoryDiaSeguinte : PulsoApiFactoryNoite;

/// <summary>
/// A demo deixa consultas marcadas para amanhã. Quando amanhã chega, a API sobe de novo e
/// o dia ainda precisa abrir cheio, mesmo já tendo essas consultas.
/// </summary>
public class DemoDiaSeguinteTests(PulsoApiFactoryDiaSeguinte api) : IClassFixture<PulsoApiFactoryDiaSeguinte>
{
    [Fact]
    public async Task Dia_seguinte_abre_com_atendidos_e_fila_mesmo_com_as_consultas_marcadas_na_vespera()
    {
        // Subiu hoje (04/03, 21:00): o dia 05/03 ficou com algumas consultas marcadas.
        var relogio = (FakeTimeProvider)api.Services.GetRequiredService<TimeProvider>();

        // No dia seguinte, às 21:00, a API acorda e roda a demo de novo.
        relogio.Advance(TimeSpan.FromDays(1));
        using (var escopo = api.Services.CreateScope())
            await DadosDemo.CriarAsync(escopo.ServiceProvider, PulsoApiFactory.SenhaDemo);

        var recepcao = await api.ClienteLogadoAsync("recepcao@pulso.demo");
        var dia = (await recepcao.GetFromJsonAsync<List<AgendamentoDto>>("/agenda/consultas?data=2030-03-05"))!;

        Assert.Equal(8, dia.Count(c => c.Status == nameof(StatusAgendamento.Atendido)));
        Assert.Equal(2, dia.Count(c => c.Status == nameof(StatusAgendamento.Chegou)));
        Assert.DoesNotContain(dia, c => c.Status == nameof(StatusAgendamento.Marcado));
    }
}
