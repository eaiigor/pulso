namespace Pulso.Api.Pacientes;

public class Paciente
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Nome { get; set; } = "";
    public string Cpf { get; set; } = "";           // só os 11 dígitos
    public DateOnly DataNascimento { get; set; }
    public string Telefone { get; set; } = "";
    public string? Email { get; set; }

    public Guid ConvenioId { get; set; }
    public Convenio Convenio { get; set; } = null!;
    public string? Carteirinha { get; set; }         // número da carteirinha do convênio
    public string? Plano { get; set; }
}

/// <summary>Convênio (operadora de saúde) ou Particular. O registro ANS entra na guia TISS.</summary>
public class Convenio
{
    public Guid Id { get; set; } = Guid.CreateVersion7();
    public string Nome { get; set; } = "";
    public string? RegistroAns { get; set; }        // vazio = Particular

    public bool Particular => RegistroAns is null;
}
