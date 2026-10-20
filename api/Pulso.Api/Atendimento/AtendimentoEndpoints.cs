using System.Security.Claims;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pulso.Api.Agenda;
using Pulso.Api.Faturamento;
using Pulso.Api.Shared;

namespace Pulso.Api.Atendimento;

/// <summary>O que o painel da recepção mostra: a chamada atual e as anteriores do dia.</summary>
public record PainelDto(Chamada? Atual, List<Chamada> Anteriores);

public record Finalizar(string Anotacao);

/// <summary>Consulta finalizada e o número da guia TISS (null quando é particular).</summary>
public record Finalizado(AgendamentoDto Consulta, int? NumeroGuia);

public class FinalizarValidator : AbstractValidator<Finalizar>
{
    public FinalizarValidator()
    {
        RuleFor(f => f.Anotacao).NotEmpty().WithMessage("Escreva a anotação do atendimento.")
            .MaximumLength(4000).WithMessage("Anotação muito longa (máximo de 4000 caracteres).");
    }
}

public static class AtendimentoEndpoints
{
    public static void MapAtendimento(this WebApplication app)
    {
        // Fila do dia: quem ainda vai chegar, quem está aguardando e quem está em atendimento.
        app.MapGet("/fila", async (Guid? profissionalId, PulsoDbContext db, IOptions<Clinica> opcoes, TimeProvider relogio) =>
            {
                var clinica = opcoes.Value;
                var hoje = clinica.Hoje(relogio);
                return await AgendaEndpoints.BuscarConsultas(db, clinica, hoje, profissionalId);
            })
            .RequireAuthorization()
            .WithTags("Atendimento");

        // Check-in: o paciente chegou na recepção. Só vale para consultas de hoje.
        app.MapPost("/agenda/{id:guid}/checkin", async (Guid id, PulsoDbContext db, Painel painel, IOptions<Clinica> opcoes, TimeProvider relogio) =>
            {
                var clinica = opcoes.Value;
                var agendamento = await db.Agendamentos.FindAsync(id);
                if (agendamento is null)
                    return Results.NotFound();
                if (agendamento.Status != StatusAgendamento.Marcado)
                    return Results.Problem("O check-in dessa consulta já foi feito ou ela foi cancelada.", statusCode: StatusCodes.Status400BadRequest);
                if (DateOnly.FromDateTime(clinica.ParaFuso(agendamento.Inicio).DateTime) != clinica.Hoje(relogio))
                    return Results.Problem("Check-in só pode ser feito no dia da consulta.", statusCode: StatusCodes.Status400BadRequest);

                agendamento.Status = StatusAgendamento.Chegou;
                agendamento.ChegouEm = relogio.GetUtcNow();
                await db.SaveChangesAsync();
                await painel.AvisarFilaAsync();
                return Results.Ok(await AgendaEndpoints.BuscarUma(db, clinica, id));
            })
            .RequireAuthorization(Perfis.PodeAgendar)
            .WithTags("Atendimento");

        // Chamar no painel. O profissional só chama os próprios pacientes; recepção e admin chamam qualquer um.
        // Chamar de novo quem já foi chamado repete a chamada no painel.
        app.MapPost("/agenda/{id:guid}/chamar", async (Guid id, ClaimsPrincipal usuario, PulsoDbContext db, Painel painel,
                IOptions<Clinica> opcoes, TimeProvider relogio) =>
            {
                var agendamento = await db.Agendamentos
                    .Include(a => a.Paciente)
                    .Include(a => a.Profissional)
                    .FirstOrDefaultAsync(a => a.Id == id);
                if (agendamento is null)
                    return Results.NotFound();
                if (agendamento.Status is not (StatusAgendamento.Chegou or StatusAgendamento.EmAtendimento))
                    return Results.Problem("Só dá para chamar quem já fez check-in.", statusCode: StatusCodes.Status400BadRequest);

                if (!usuario.IsInRole(Perfis.Admin) && !usuario.IsInRole(Perfis.Recepcao) &&
                    agendamento.Profissional.UsuarioId != usuario.FindFirstValue(ClaimTypes.NameIdentifier))
                    return Results.Problem("Você só pode chamar os seus pacientes.", statusCode: StatusCodes.Status403Forbidden);

                agendamento.Status = StatusAgendamento.EmAtendimento;
                agendamento.ChamadoEm = relogio.GetUtcNow();
                await db.SaveChangesAsync();

                await painel.ChamarAsync(ParaChamada(agendamento, opcoes.Value));
                return Results.Ok(await AgendaEndpoints.BuscarUma(db, opcoes.Value, id));
            })
            .RequireAuthorization()
            .WithTags("Atendimento");

        // Finalizar o atendimento: grava a anotação do profissional e, se for convênio, gera a guia TISS.
        // Só o profissional da consulta (ou o admin) finaliza; a recepção não.
        app.MapPost("/agenda/{id:guid}/finalizar", async (Guid id, Finalizar entrada, ClaimsPrincipal usuario, PulsoDbContext db,
                FaturamentoService faturamento, Painel painel, IOptions<Clinica> opcoes, TimeProvider relogio) =>
            {
                var agendamento = await db.Agendamentos
                    .Include(a => a.Paciente).ThenInclude(p => p.Convenio)
                    .Include(a => a.Profissional)
                    .FirstOrDefaultAsync(a => a.Id == id);
                if (agendamento is null)
                    return Results.NotFound();
                if (agendamento.Status != StatusAgendamento.EmAtendimento)
                    return Results.Problem(agendamento.Status == StatusAgendamento.Atendido
                        ? "Esse atendimento já foi finalizado e não pode ser alterado."
                        : "Só dá para finalizar depois de chamar o paciente.", statusCode: StatusCodes.Status400BadRequest);

                if (!usuario.IsInRole(Perfis.Admin) &&
                    agendamento.Profissional.UsuarioId != usuario.FindFirstValue(ClaimTypes.NameIdentifier))
                    return Results.Problem("Só o profissional da consulta pode finalizar o atendimento.", statusCode: StatusCodes.Status403Forbidden);

                if (FaturamentoService.PendenciaParaGuia(agendamento) is { } pendencia)
                    return Results.Problem(pendencia, statusCode: StatusCodes.Status400BadRequest);

                agendamento.Status = StatusAgendamento.Atendido;
                agendamento.AtendidoEm = relogio.GetUtcNow();
                agendamento.Anotacao = entrada.Anotacao.Trim();

                var guia = await faturamento.GerarAsync(agendamento);
                if (guia is not null)
                    db.Guias.Add(guia);

                await db.SaveChangesAsync();   // atendimento e guia gravados juntos
                await painel.AvisarFilaAsync();

                return Results.Ok(new Finalizado(await AgendaEndpoints.BuscarUma(db, opcoes.Value, id), guia?.Numero));
            })
            .Validar<Finalizar>()
            .RequireAuthorization()
            .WithTags("Atendimento");

        // Painel da TV da recepção: aberto, sem login, só com nome curto e sala.
        app.MapGet("/painel", async (PulsoDbContext db, IOptions<Clinica> opcoes, TimeProvider relogio) =>
            {
                var clinica = opcoes.Value;
                var hoje = clinica.Hoje(relogio);
                var de = clinica.NoFuso(hoje, TimeOnly.MinValue).ToUniversalTime();

                var chamadas = await db.Agendamentos.AsNoTracking()
                    .Include(a => a.Paciente)
                    .Include(a => a.Profissional)
                    .Where(a => a.ChamadoEm >= de)
                    .OrderByDescending(a => a.ChamadoEm)
                    .Take(6)
                    .ToListAsync();

                var lista = chamadas.Select(a => ParaChamada(a, clinica)).ToList();
                return new PainelDto(lista.FirstOrDefault(), lista.Skip(1).ToList());
            })
            .AllowAnonymous()
            .WithTags("Atendimento");

        app.MapHub<PainelHub>("/hubs/painel");
    }

    private static Chamada ParaChamada(Agendamento a, Clinica clinica) => new(
        Painel.NomeCurto(a.Paciente.Nome),
        a.Profissional.Sala,
        a.Profissional.Nome,
        clinica.ParaFuso(a.ChamadoEm!.Value).ToString("HH:mm"));
}
