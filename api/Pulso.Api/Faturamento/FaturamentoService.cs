using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pulso.Api.Agenda;
using Pulso.Api.Shared;

namespace Pulso.Api.Faturamento;

/// <summary>Gera a guia TISS de uma consulta atendida.</summary>
public class FaturamentoService(PulsoDbContext db, ValidadorTiss validador, IOptions<Clinica> opcoes, TimeProvider relogio)
{
    private readonly Clinica _clinica = opcoes.Value;

    /// <summary>
    /// O que falta para a consulta poder gerar guia. Null = pode (ou é particular e não precisa de guia).
    /// </summary>
    public static string? PendenciaParaGuia(Agendamento a) =>
        !a.Paciente.Convenio.Particular && string.IsNullOrWhiteSpace(a.Paciente.Carteirinha)
            ? "O paciente é de convênio e está sem o número da carteirinha. Cadastre antes de finalizar."
            : null;

    /// <summary>
    /// Cria a guia (sem salvar) para uma consulta de convênio. Particular não gera guia: devolve null.
    /// O agendamento precisa vir com Paciente, Convenio e Profissional carregados.
    /// </summary>
    public async Task<Guia?> GerarAsync(Agendamento a)
    {
        var convenio = a.Paciente.Convenio;
        if (convenio.Particular)
            return null;

        // Primeira consulta do paciente com este profissional? Entra na guia como "primeira" ou "seguimento".
        var jaFoiAtendido = await db.Agendamentos.AnyAsync(x =>
            x.Id != a.Id &&
            x.PacienteId == a.PacienteId &&
            x.ProfissionalId == a.ProfissionalId &&
            x.Status == StatusAgendamento.Atendido);

        var numero = await db.Database.SqlQueryRaw<int>("SELECT nextval('\"NumeroGuia\"')::int AS \"Value\"").SingleAsync();
        var agora = _clinica.ParaFuso(relogio.GetUtcNow());

        var xml = GuiaTiss.Gerar(new DadosGuia(
            numero,
            agora,
            convenio.RegistroAns!,
            a.Paciente.Carteirinha!,
            _clinica.Cnpj,
            _clinica.Cnes,
            a.Profissional.Nome,
            a.Profissional.Conselho,
            a.Profissional.NumeroConselho,
            a.Profissional.UfConselho,
            a.Profissional.Cbo,
            DateOnly.FromDateTime(_clinica.ParaFuso(a.Inicio).DateTime),
            !jaFoiAtendido,
            _clinica.CodigoConsulta,
            _clinica.ValorConsulta,
            a.Observacao));

        // Uma guia fora do padrão seria recusada pela operadora: melhor parar aqui com o motivo.
        var erros = validador.Validar(xml);
        if (erros.Count > 0)
            throw new InvalidOperationException("A guia TISS gerada não passou na validação: " + string.Join(" | ", erros));

        return new Guia
        {
            Numero = numero,
            AgendamentoId = a.Id,
            Valor = _clinica.ValorConsulta,
            GeradaEm = relogio.GetUtcNow(),
            Xml = GuiaTiss.ParaTexto(xml),
        };
    }
}
