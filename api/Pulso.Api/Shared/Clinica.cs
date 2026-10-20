namespace Pulso.Api.Shared;

/// <summary>Configurações da clínica (seção "Clinica" do appsettings).</summary>
public class Clinica
{
    public string FusoHorario { get; set; } = "America/Sao_Paulo";
    public TimeOnly Abertura { get; set; } = new(8, 0);
    public TimeOnly Fechamento { get; set; } = new(18, 0);
    public int MinutosPorConsulta { get; set; } = 30;

    // Dados que vão na guia TISS. Os da demonstração são fictícios.
    public string Cnpj { get; set; } = "";
    public string Cnes { get; set; } = "";
    public string CodigoConsulta { get; set; } = "10101012";   // TUSS: consulta em consultório
    public decimal ValorConsulta { get; set; } = 150m;

    public TimeZoneInfo Fuso => TimeZoneInfo.FindSystemTimeZoneById(FusoHorario);

    public DateOnly Hoje(TimeProvider relogio) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(relogio.GetUtcNow(), Fuso).DateTime);

    /// <summary>Horários de início das consultas no dia, já com o fuso da clínica.</summary>
    public IEnumerable<DateTimeOffset> Horarios(DateOnly dia)
    {
        for (var hora = Abertura; hora < Fechamento; hora = hora.AddMinutes(MinutosPorConsulta))
            yield return NoFuso(dia, hora);
    }

    public DateTimeOffset NoFuso(DateOnly dia, TimeOnly hora)
    {
        var local = dia.ToDateTime(hora);
        return new DateTimeOffset(local, Fuso.GetUtcOffset(local));
    }

    public DateTimeOffset ParaFuso(DateTimeOffset momento) => TimeZoneInfo.ConvertTime(momento, Fuso);

    /// <summary>O momento cai exatamente num horário de consulta, dentro do expediente?</summary>
    public bool EhHorarioValido(DateTimeOffset momento)
    {
        var local = ParaFuso(momento);
        var dia = DateOnly.FromDateTime(local.DateTime);
        return Horarios(dia).Any(h => h == local);
    }
}
