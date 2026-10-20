using Microsoft.AspNetCore.Identity;

namespace Pulso.Api.Shared;

public class Usuario : IdentityUser
{
    public string Nome { get; set; } = "";
}

public static class Perfis
{
    public const string Admin = "admin";
    public const string Recepcao = "recepcao";
    public const string Profissional = "profissional";

    public static readonly string[] Todos = [Admin, Recepcao, Profissional];

    /// <summary>Regra de acesso: cadastrar pacientes e mexer na agenda (recepção e admin).</summary>
    public const string PodeAgendar = "PodeAgendar";
}
