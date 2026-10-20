using Pulso.Api.Pacientes;
using Pulso.Api.Profissionais;

namespace Pulso.Api.Agenda;

public class Agendamento
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    public Guid PacienteId { get; set; }
    public Paciente Paciente { get; set; } = null!;

    public Guid ProfissionalId { get; set; }
    public Profissional Profissional { get; set; } = null!;

    /// <summary>Início da consulta, gravado em UTC. A duração vem da configuração da clínica.</summary>
    public DateTimeOffset Inicio { get; set; }

    public StatusAgendamento Status { get; set; } = StatusAgendamento.Marcado;
    public string? Observacao { get; set; }
    public DateTimeOffset CriadoEm { get; set; }

    /// <summary>Hora do check-in na recepção.</summary>
    public DateTimeOffset? ChegouEm { get; set; }

    /// <summary>Última vez que o paciente foi chamado no painel.</summary>
    public DateTimeOffset? ChamadoEm { get; set; }

    /// <summary>Anotação do profissional. Depois de finalizada não muda mais (como no prontuário).</summary>
    public string? Anotacao { get; set; }

    public DateTimeOffset? AtendidoEm { get; set; }
}

// Caminho normal: Marcado -> Chegou (check-in) -> EmAtendimento (chamado) -> Atendido (finalizado).
public enum StatusAgendamento
{
    Marcado,
    Cancelado,
    Chegou,
    EmAtendimento,
    Atendido,
}
