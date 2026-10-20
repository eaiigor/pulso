using Npgsql;

namespace Pulso.Api.Shared;

public static class Conexao
{
    /// <summary>
    /// Aceita a conexão do banco nos dois formatos: o do Npgsql ("Host=...;Username=...") e a URL que
    /// o Neon e o Render mostram ("postgresql://usuario:senha@host/banco?sslmode=require").
    /// Assim dá para colar a URL do painel do Neon direto na configuração.
    /// </summary>
    public static string? Normalizar(string? conexao)
    {
        if (string.IsNullOrWhiteSpace(conexao) || !conexao.StartsWith("postgres", StringComparison.OrdinalIgnoreCase))
            return conexao;

        var url = new Uri(conexao);
        var usuarioSenha = url.UserInfo.Split(':', 2);

        return new NpgsqlConnectionStringBuilder
        {
            Host = url.Host,
            Port = url.IsDefaultPort || url.Port <= 0 ? 5432 : url.Port,
            Database = url.AbsolutePath.TrimStart('/'),
            Username = Uri.UnescapeDataString(usuarioSenha[0]),
            Password = usuarioSenha.Length > 1 ? Uri.UnescapeDataString(usuarioSenha[1]) : null,
            SslMode = LerSslMode(url.Query),
        }.ConnectionString;
    }

    /// <summary>Usa o "sslmode" da URL; sem ele, exige conexão criptografada (o Neon só aceita assim).</summary>
    private static SslMode LerSslMode(string query)
    {
        var valor = query.TrimStart('?').Split('&')
            .Select(p => p.Split('=', 2))
            .FirstOrDefault(p => p[0].Equals("sslmode", StringComparison.OrdinalIgnoreCase))?
            .ElementAtOrDefault(1);

        return Enum.TryParse<SslMode>(valor, ignoreCase: true, out var modo) ? modo : SslMode.Require;
    }
}
