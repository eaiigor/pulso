using Pulso.Api.Agenda;

namespace Pulso.Api.Faturamento;

/// <summary>Guia de consulta TISS gerada ao finalizar o atendimento de um paciente de convênio.</summary>
public class Guia
{
    public Guid Id { get; set; } = Guid.CreateVersion7();

    /// <summary>Número da guia no prestador (sequencial, vem de uma sequence do banco).</summary>
    public int Numero { get; set; }

    public Guid AgendamentoId { get; set; }
    public Agendamento Agendamento { get; set; } = null!;

    public decimal Valor { get; set; }
    public DateTimeOffset GeradaEm { get; set; }

    /// <summary>XML completo da mensagem TISS, já validado contra os esquemas da ANS.</summary>
    public string Xml { get; set; } = "";
}
