using Microsoft.EntityFrameworkCore;
using Pulso.Api.Shared;

namespace Pulso.Api.Profissionais;

/// <summary>Quem atende. O conselho (CRM, CRP...) entra na guia TISS.</summary>
public class Profissional
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Nome { get; set; } = "";
    public string Especialidade { get; set; } = "";
    public string Conselho { get; set; } = "CRM";
    public string NumeroConselho { get; set; } = "";
    public string UfConselho { get; set; } = "";

    /// <summary>Onde atende ("Consultório 1"). Aparece no painel de chamada.</summary>
    public string Sala { get; set; } = "";

    /// <summary>Código CBO da ocupação (ex.: 225125 = médico clínico). Obrigatório na guia TISS.</summary>
    public string Cbo { get; set; } = "";

    /// <summary>Login do profissional, quando ele usa o sistema.</summary>
    public string? UsuarioId { get; set; }
}

public record ProfissionalDto(Guid Id, string Nome, string Especialidade, string Registro, string Sala);

public static class ProfissionaisEndpoints
{
    public static void MapProfissionais(this WebApplication app)
    {
        app.MapGet("/profissionais", async (PulsoDbContext db) =>
                await db.Profissionais.AsNoTracking()
                    .OrderBy(p => p.Nome)
                    .Select(p => new ProfissionalDto(p.Id, p.Nome, p.Especialidade, p.Conselho + " " + p.NumeroConselho + "/" + p.UfConselho, p.Sala))
                    .ToListAsync())
            .RequireAuthorization()
            .WithTags("Profissionais");
    }
}
