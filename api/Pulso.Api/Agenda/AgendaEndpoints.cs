using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pulso.Api.Atendimento;
using Pulso.Api.Shared;

namespace Pulso.Api.Agenda;

public record MarcarConsulta(Guid PacienteId, Guid ProfissionalId, DateTimeOffset Inicio, string? Observacao);
public record Remarcar(DateTimeOffset Inicio);

public record AgendamentoDto(
    Guid Id, DateTimeOffset Inicio, string Hora,
    Guid PacienteId, string Paciente, string Convenio,
    Guid ProfissionalId, string Profissional,
    string Status, string? Observacao,
    DateTimeOffset? ChegouEm, DateTimeOffset? ChamadoEm);

/// <summary>Um horário da agenda do dia: livre ou com a consulta marcada.</summary>
public record Horario(DateTimeOffset Inicio, string Hora, bool Passou, AgendamentoDto? Agendamento);

public static class AgendaEndpoints
{
    private const string HorarioOcupado = "Esse horário acabou de ser ocupado. Escolha outro.";

    public static void MapAgenda(this WebApplication app)
    {
        var grupo = app.MapGroup("/agenda").RequireAuthorization().WithTags("Agenda");

        // Agenda de um profissional num dia, com todos os horários (livres e ocupados).
        grupo.MapGet("/", async (DateOnly data, Guid profissionalId, PulsoDbContext db, IOptions<Clinica> opcoes, TimeProvider relogio) =>
        {
            var clinica = opcoes.Value;
            var consultas = await BuscarConsultas(db, clinica, data, profissionalId);
            var agora = relogio.GetUtcNow();

            return clinica.Horarios(data).Select(inicio => new Horario(
                inicio,
                inicio.ToString("HH:mm"),
                inicio <= agora,
                consultas.FirstOrDefault(c => c.Inicio == inicio)));
        });

        // Todas as consultas do dia (de todos os profissionais), para a tela inicial.
        grupo.MapGet("/consultas", async (DateOnly? data, PulsoDbContext db, IOptions<Clinica> opcoes, TimeProvider relogio) =>
        {
            var clinica = opcoes.Value;
            return await BuscarConsultas(db, clinica, data ?? clinica.Hoje(relogio), profissionalId: null);
        });

        grupo.MapPost("/", async (MarcarConsulta entrada, PulsoDbContext db, AgendaService agenda, Painel painel, IOptions<Clinica> opcoes, TimeProvider relogio) =>
            {
                if (!await db.Pacientes.AnyAsync(p => p.Id == entrada.PacienteId))
                    return Results.Problem("Paciente não encontrado.", statusCode: StatusCodes.Status404NotFound);
                if (!await db.Profissionais.AnyAsync(p => p.Id == entrada.ProfissionalId))
                    return Results.Problem("Profissional não encontrado.", statusCode: StatusCodes.Status404NotFound);

                if (await agenda.VerificarHorarioAsync(entrada.Inicio, entrada.ProfissionalId, entrada.PacienteId) is { } erro)
                    return Results.Problem(erro.Mensagem, statusCode: erro.Status);

                var agendamento = new Agendamento
                {
                    PacienteId = entrada.PacienteId,
                    ProfissionalId = entrada.ProfissionalId,
                    Inicio = entrada.Inicio.ToUniversalTime(),
                    Observacao = string.IsNullOrWhiteSpace(entrada.Observacao) ? null : entrada.Observacao.Trim(),
                    CriadoEm = relogio.GetUtcNow(),
                };
                db.Agendamentos.Add(agendamento);

                if (!await agenda.SalvarAsync())
                    return Results.Problem(HorarioOcupado, statusCode: StatusCodes.Status409Conflict);

                await painel.AvisarFilaAsync();
                return Results.Created($"/agenda/{agendamento.Id}", await BuscarUma(db, opcoes.Value, agendamento.Id));
            })
            .Validar<MarcarConsulta>()
            .RequireAuthorization(Perfis.PodeAgendar);

        grupo.MapPost("/{id:guid}/remarcar", async (Guid id, Remarcar entrada, PulsoDbContext db, AgendaService agenda, Painel painel, IOptions<Clinica> opcoes) =>
            {
                var agendamento = await db.Agendamentos.FindAsync(id);
                if (agendamento is null)
                    return Results.NotFound();
                if (agendamento.Status != StatusAgendamento.Marcado)
                    return Results.Problem("Só dá para remarcar consulta que ainda não começou (sem check-in).", statusCode: StatusCodes.Status400BadRequest);

                if (await agenda.VerificarHorarioAsync(entrada.Inicio, agendamento.ProfissionalId, agendamento.PacienteId, agendamento.Id) is { } erro)
                    return Results.Problem(erro.Mensagem, statusCode: erro.Status);

                agendamento.Inicio = entrada.Inicio.ToUniversalTime();
                if (!await agenda.SalvarAsync())
                    return Results.Problem(HorarioOcupado, statusCode: StatusCodes.Status409Conflict);

                await painel.AvisarFilaAsync();
                return Results.Ok(await BuscarUma(db, opcoes.Value, id));
            })
            .RequireAuthorization(Perfis.PodeAgendar);

        grupo.MapPost("/{id:guid}/cancelar", async (Guid id, PulsoDbContext db, Painel painel, IOptions<Clinica> opcoes) =>
            {
                var agendamento = await db.Agendamentos.FindAsync(id);
                if (agendamento is null)
                    return Results.NotFound();
                if (agendamento.Status != StatusAgendamento.Marcado)
                    return Results.Problem("Só dá para cancelar consulta que ainda não começou (sem check-in).", statusCode: StatusCodes.Status400BadRequest);

                agendamento.Status = StatusAgendamento.Cancelado;
                await db.SaveChangesAsync();
                await painel.AvisarFilaAsync();
                return Results.Ok(await BuscarUma(db, opcoes.Value, id));
            })
            .RequireAuthorization(Perfis.PodeAgendar);
    }

    internal static async Task<List<AgendamentoDto>> BuscarConsultas(PulsoDbContext db, Clinica clinica, DateOnly data, Guid? profissionalId)
    {
        var de = clinica.NoFuso(data, TimeOnly.MinValue).ToUniversalTime();
        var ate = clinica.NoFuso(data.AddDays(1), TimeOnly.MinValue).ToUniversalTime();

        var consulta = db.Agendamentos.AsNoTracking()
            .Where(a => a.Inicio >= de && a.Inicio < ate && a.Status != StatusAgendamento.Cancelado);
        if (profissionalId is not null)
            consulta = consulta.Where(a => a.ProfissionalId == profissionalId);

        return await Projetar(consulta.OrderBy(a => a.Inicio), clinica);
    }

    internal static async Task<AgendamentoDto> BuscarUma(PulsoDbContext db, Clinica clinica, Guid id) =>
        (await Projetar(db.Agendamentos.AsNoTracking().Where(a => a.Id == id), clinica)).Single();

    internal static async Task<List<AgendamentoDto>> Projetar(IQueryable<Agendamento> consulta, Clinica clinica)
    {
        var linhas = await consulta.Select(a => new
        {
            a.Id, a.Inicio, a.PacienteId, Paciente = a.Paciente.Nome, Convenio = a.Paciente.Convenio.Nome,
            a.ProfissionalId, Profissional = a.Profissional.Nome, a.Status, a.Observacao, a.ChegouEm, a.ChamadoEm,
        }).ToListAsync();

        return linhas.Select(a =>
        {
            var inicio = clinica.ParaFuso(a.Inicio);
            return new AgendamentoDto(a.Id, inicio, inicio.ToString("HH:mm"), a.PacienteId, a.Paciente, a.Convenio,
                a.ProfissionalId, a.Profissional, a.Status.ToString(), a.Observacao,
                a.ChegouEm is { } chegou ? clinica.ParaFuso(chegou) : null,
                a.ChamadoEm is { } chamado ? clinica.ParaFuso(chamado) : null);
        }).ToList();
    }
}

public class MarcarConsultaValidator : AbstractValidator<MarcarConsulta>
{
    public MarcarConsultaValidator()
    {
        RuleFor(m => m.PacienteId).NotEmpty().WithMessage("Escolha o paciente.");
        RuleFor(m => m.ProfissionalId).NotEmpty().WithMessage("Escolha o profissional.");
        RuleFor(m => m.Observacao).MaximumLength(500).WithMessage("Observação muito longa.");
    }
}
