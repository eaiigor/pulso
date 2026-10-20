using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Pulso.Api.Shared;

namespace Pulso.Api.Pacientes;

public record PacienteEntrada(
    string Nome,
    string Cpf,
    DateOnly DataNascimento,
    string Telefone,
    string? Email,
    Guid ConvenioId,
    string? Carteirinha,
    string? Plano);

/// <summary>Paciente na lista: CPF mascarado.</summary>
public record PacienteResumo(Guid Id, string Nome, string Cpf, DateOnly DataNascimento, string Telefone, string Convenio);

/// <summary>Paciente aberto para edição: CPF completo.</summary>
public record PacienteDetalhe(
    Guid Id, string Nome, string Cpf, DateOnly DataNascimento, string Telefone, string? Email,
    Guid ConvenioId, string Convenio, string? Carteirinha, string? Plano);

public record ConvenioDto(Guid Id, string Nome, string? RegistroAns);

public static class PacientesEndpoints
{
    public static void MapPacientes(this WebApplication app)
    {
        var grupo = app.MapGroup("/pacientes").RequireAuthorization().WithTags("Pacientes");

        // Busca por nome (parte) ou CPF. Sem busca, traz os 50 primeiros em ordem alfabética.
        grupo.MapGet("/", async (string? busca, PulsoDbContext db) =>
        {
            var consulta = db.Pacientes.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(busca))
            {
                // Tem letra: busca pelo nome. Só números (com ou sem pontuação): busca pelo começo do CPF.
                consulta = busca.Any(char.IsLetter)
                    ? consulta.Where(p => EF.Functions.ILike(p.Nome, $"%{busca.Trim()}%"))
                    : consulta.Where(p => p.Cpf.StartsWith(Cpf.SoDigitos(busca)));
            }

            var pacientes = await consulta
                .OrderBy(p => p.Nome)
                .Take(50)
                .Select(p => new { p.Id, p.Nome, p.Cpf, p.DataNascimento, p.Telefone, Convenio = p.Convenio.Nome })
                .ToListAsync();

            return pacientes.Select(p => new PacienteResumo(p.Id, p.Nome, Cpf.Mascarar(p.Cpf), p.DataNascimento, p.Telefone, p.Convenio));
        });

        grupo.MapGet("/{id:guid}", async (Guid id, PulsoDbContext db) =>
        {
            var p = await db.Pacientes.AsNoTracking().Include(p => p.Convenio).FirstOrDefaultAsync(p => p.Id == id);
            return p is null ? Results.NotFound() : Results.Ok(ParaDetalhe(p));
        });

        grupo.MapPost("/", async (PacienteEntrada entrada, PulsoDbContext db) =>
            {
                var paciente = new Paciente();
                if (await Aplicar(entrada, paciente, db) is { } erro)
                    return erro;

                db.Pacientes.Add(paciente);
                await db.SaveChangesAsync();
                await db.Entry(paciente).Reference(p => p.Convenio).LoadAsync();
                return Results.Created($"/pacientes/{paciente.Id}", ParaDetalhe(paciente));
            })
            .Validar<PacienteEntrada>()
            .RequireAuthorization(Perfis.PodeAgendar);

        grupo.MapPut("/{id:guid}", async (Guid id, PacienteEntrada entrada, PulsoDbContext db) =>
            {
                var paciente = await db.Pacientes.FindAsync(id);
                if (paciente is null)
                    return Results.NotFound();

                if (await Aplicar(entrada, paciente, db) is { } erro)
                    return erro;

                await db.SaveChangesAsync();
                await db.Entry(paciente).Reference(p => p.Convenio).LoadAsync();
                return Results.Ok(ParaDetalhe(paciente));
            })
            .Validar<PacienteEntrada>()
            .RequireAuthorization(Perfis.PodeAgendar);

        app.MapGet("/convenios", async (PulsoDbContext db) =>
                await db.Convenios.AsNoTracking()
                    .OrderBy(c => c.RegistroAns != null).ThenBy(c => c.Nome)   // Particular primeiro
                    .Select(c => new ConvenioDto(c.Id, c.Nome, c.RegistroAns))
                    .ToListAsync())
            .RequireAuthorization()
            .WithTags("Pacientes");
    }

    /// <summary>Copia os dados da entrada para o paciente. Devolve um erro se o CPF já existir ou o convênio não existir.</summary>
    private static async Task<IResult?> Aplicar(PacienteEntrada e, Paciente p, PulsoDbContext db)
    {
        var cpf = Cpf.SoDigitos(e.Cpf);
        if (await db.Pacientes.AnyAsync(x => x.Cpf == cpf && x.Id != p.Id))
            return Results.Problem("Já existe um paciente com este CPF.", statusCode: StatusCodes.Status409Conflict);

        if (!await db.Convenios.AnyAsync(c => c.Id == e.ConvenioId))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["convenioId"] = ["Convênio não encontrado."] });

        p.Nome = e.Nome.Trim();
        p.Cpf = cpf;
        p.DataNascimento = e.DataNascimento;
        p.Telefone = e.Telefone.Trim();
        p.Email = string.IsNullOrWhiteSpace(e.Email) ? null : e.Email.Trim();
        p.ConvenioId = e.ConvenioId;
        p.Carteirinha = string.IsNullOrWhiteSpace(e.Carteirinha) ? null : e.Carteirinha.Trim();
        p.Plano = string.IsNullOrWhiteSpace(e.Plano) ? null : e.Plano.Trim();
        return null;
    }

    private static PacienteDetalhe ParaDetalhe(Paciente p) => new(
        p.Id, p.Nome, Cpf.Formatar(p.Cpf), p.DataNascimento, p.Telefone, p.Email,
        p.ConvenioId, p.Convenio.Nome, p.Carteirinha, p.Plano);
}

public class PacienteEntradaValidator : AbstractValidator<PacienteEntrada>
{
    public PacienteEntradaValidator(TimeProvider relogio)
    {
        RuleFor(p => p.Nome).NotEmpty().WithMessage("Informe o nome.")
            .MaximumLength(120).WithMessage("Nome muito longo.");
        RuleFor(p => p.Cpf).Must(Cpf.Valido).WithMessage("CPF inválido.");
        RuleFor(p => p.DataNascimento)
            .Must(d => d <= DateOnly.FromDateTime(relogio.GetUtcNow().Date)).WithMessage("A data de nascimento não pode ser no futuro.")
            .Must(d => d.Year >= 1900).WithMessage("Data de nascimento inválida.");
        RuleFor(p => p.Telefone).Must(t => t.Count(char.IsDigit) is >= 10 and <= 11)
            .WithMessage("Informe o telefone com DDD.");
        RuleFor(p => p.Email).EmailAddress().When(p => !string.IsNullOrWhiteSpace(p.Email))
            .WithMessage("E-mail inválido.");
        RuleFor(p => p.ConvenioId).NotEmpty().WithMessage("Escolha o convênio.");
    }
}
