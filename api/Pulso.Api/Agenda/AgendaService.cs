using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Pulso.Api.Shared;

namespace Pulso.Api.Agenda;

/// <summary>Regras da agenda: horário válido, no futuro e livre.</summary>
public class AgendaService(PulsoDbContext db, IOptions<Clinica> clinica, TimeProvider relogio)
{
    private readonly Clinica _clinica = clinica.Value;

    /// <summary>Confere se dá para usar o horário. Devolve a mensagem de erro, ou null se estiver tudo certo.</summary>
    public async Task<(int Status, string Mensagem)?> VerificarHorarioAsync(
        DateTimeOffset inicio, Guid profissionalId, Guid pacienteId, Guid? ignorarAgendamentoId = null)
    {
        if (!_clinica.EhHorarioValido(inicio))
            return (StatusCodes.Status400BadRequest,
                $"Escolha um horário entre {_clinica.Abertura:HH\\:mm} e {_clinica.Fechamento:HH\\:mm}, de {_clinica.MinutosPorConsulta} em {_clinica.MinutosPorConsulta} minutos.");

        if (inicio <= relogio.GetUtcNow())
            return (StatusCodes.Status400BadRequest, "Esse horário já passou.");

        var ocupados = db.Agendamentos.Where(a =>
            a.Inicio == inicio.ToUniversalTime() &&
            a.Status != StatusAgendamento.Cancelado &&
            a.Id != ignorarAgendamentoId);

        if (await ocupados.AnyAsync(a => a.ProfissionalId == profissionalId))
            return (StatusCodes.Status409Conflict, "Esse horário já está ocupado na agenda do profissional.");

        if (await ocupados.AnyAsync(a => a.PacienteId == pacienteId))
            return (StatusCodes.Status409Conflict, "O paciente já tem uma consulta nesse horário.");

        return null;
    }

    /// <summary>
    /// Salva e trata o caso raro de duas pessoas marcarem o mesmo horário ao mesmo tempo:
    /// o índice único do banco barra a segunda e ela recebe a mensagem de horário ocupado.
    /// </summary>
    public async Task<bool> SalvarAsync()
    {
        try
        {
            await db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException e) when (e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            return false;
        }
    }
}
