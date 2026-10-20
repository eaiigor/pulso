using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Pulso.Api.Shared;

namespace Pulso.Api.Acesso;

public static class AcessoEndpoints
{
    // Das rotas que o Identity cria, só estas ficam abertas. Cadastro é feito pelo admin, não pela tela de login.
    private static readonly string[] RotasLiberadas = ["/auth/login", "/auth/refresh"];

    public static void MapAcesso(this WebApplication app)
    {
        app.MapGroup("/auth")
            .MapIdentityApi<Usuario>()
            .AddEndpointFilter(async (contexto, proximo) =>
            {
                var rota = contexto.HttpContext.Request.Path.Value ?? "";
                return RotasLiberadas.Contains(rota, StringComparer.OrdinalIgnoreCase)
                    ? await proximo(contexto)
                    : Results.NotFound();
            })
            .WithTags("Acesso");

        app.MapGet("/auth/me", async (ClaimsPrincipal user, Microsoft.AspNetCore.Identity.UserManager<Usuario> usuarios, PulsoDbContext db) =>
            {
                var usuario = await usuarios.GetUserAsync(user);
                if (usuario is null)
                    return Results.Unauthorized();

                var perfis = await usuarios.GetRolesAsync(usuario);
                // Se o usuário é um profissional, a tela de atendimento já abre na fila dele.
                var profissionalId = await db.Profissionais.Where(p => p.UsuarioId == usuario.Id).Select(p => (Guid?)p.Id).FirstOrDefaultAsync();
                return Results.Ok(new UsuarioLogado(usuario.Email!, usuario.Nome, perfis, profissionalId));
            })
            .RequireAuthorization()
            .WithTags("Acesso");
    }
}

public record UsuarioLogado(string Email, string Nome, IList<string> Perfis, Guid? ProfissionalId);
