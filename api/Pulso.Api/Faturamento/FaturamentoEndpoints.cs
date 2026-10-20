using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pulso.Api.Shared;

namespace Pulso.Api.Faturamento;

public record GuiaDto(
    Guid Id, int Numero, DateTimeOffset GeradaEm, DateTimeOffset DataAtendimento,
    string Paciente, string Convenio, string Profissional, decimal Valor);

public static class FaturamentoEndpoints
{
    public static void MapFaturamento(this WebApplication app)
    {
        var grupo = app.MapGroup("/guias").RequireAuthorization(Perfis.PodeAgendar).WithTags("Faturamento");

        // Guias geradas, da mais nova para a mais antiga.
        grupo.MapGet("/", async (PulsoDbContext db, IOptions<Clinica> opcoes) =>
        {
            var clinica = opcoes.Value;
            var guias = await db.Guias.AsNoTracking()
                .OrderByDescending(g => g.Numero)
                .Take(200)
                .Select(g => new
                {
                    g.Id, g.Numero, g.GeradaEm, g.Agendamento.Inicio, g.Valor,
                    Paciente = g.Agendamento.Paciente.Nome,
                    Convenio = g.Agendamento.Paciente.Convenio.Nome,
                    Profissional = g.Agendamento.Profissional.Nome,
                })
                .ToListAsync();

            return guias.Select(g => new GuiaDto(g.Id, g.Numero, clinica.ParaFuso(g.GeradaEm), clinica.ParaFuso(g.Inicio),
                g.Paciente, g.Convenio, g.Profissional, g.Valor));
        });

        // XML da guia, em ISO-8859-1 como o padrão TISS pede.
        grupo.MapGet("/{id:guid}/xml", async (Guid id, PulsoDbContext db) =>
        {
            var guia = await db.Guias.AsNoTracking().FirstOrDefaultAsync(g => g.Id == id);
            return guia is null
                ? Results.NotFound()
                : Results.File(Encoding.Latin1.GetBytes(guia.Xml), "application/xml; charset=ISO-8859-1", $"guia-tiss-{guia.Numero}.xml");
        });
    }
}
