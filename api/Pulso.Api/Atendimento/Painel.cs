using Microsoft.AspNetCore.SignalR;

namespace Pulso.Api.Atendimento;

/// <summary>
/// Canal em tempo real (SignalR). Quem está conectado recebe:
///  - "chamada": um paciente foi chamado (o painel da TV mostra);
///  - "filaMudou": algo mudou na fila do dia (as telas buscam a fila de novo).
/// É aberto sem login, por isso só trafega o nome curto do paciente e nunca dados sensíveis.
/// </summary>
public class PainelHub : Hub;

/// <summary>Chamada como aparece no painel da recepção.</summary>
public record Chamada(string Paciente, string Sala, string Profissional, string Hora);

public class Painel(IHubContext<PainelHub> hub)
{
    public Task AvisarFilaAsync() => hub.Clients.All.SendAsync("filaMudou");

    public async Task ChamarAsync(Chamada chamada)
    {
        await hub.Clients.All.SendAsync("chamada", chamada);
        await AvisarFilaAsync();
    }

    /// <summary>
    /// Nome para mostrar em tela pública: primeiro nome + inicial do último sobrenome.
    /// "Beatriz Andrade" vira "Beatriz A." (LGPD: o mínimo para a pessoa se reconhecer).
    /// </summary>
    public static string NomeCurto(string nome)
    {
        var partes = nome.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return partes.Length == 1 ? partes[0] : $"{partes[0]} {partes[^1][0]}.";
    }
}
