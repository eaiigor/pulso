using Npgsql;
using Pulso.Api.Shared;

namespace Pulso.Tests;

public class ConexaoTests
{
    [Fact]
    public void Converte_a_url_do_neon_para_o_formato_do_npgsql()
    {
        var resultado = Conexao.Normalizar("postgresql://pulso_owner:s3nh%40forte@ep-exemplo-123.us-east-1.aws.neon.tech/pulso?sslmode=require");
        var conexao = new NpgsqlConnectionStringBuilder(resultado);

        Assert.Equal("ep-exemplo-123.us-east-1.aws.neon.tech", conexao.Host);
        Assert.Equal(5432, conexao.Port);
        Assert.Equal("pulso", conexao.Database);
        Assert.Equal("pulso_owner", conexao.Username);
        Assert.Equal("s3nh@forte", conexao.Password);   // caractere especial vem codificado na URL
        Assert.Equal(SslMode.Require, conexao.SslMode);
    }

    [Theory]
    [InlineData("postgresql://u:s@h/db", SslMode.Require)]                  // sem sslmode: criptografado
    [InlineData("postgresql://u:s@h/db?sslmode=disable", SslMode.Disable)]  // banco local, sem SSL
    [InlineData("postgres://u:s@h:6543/db?sslmode=prefer", SslMode.Prefer)]
    public void Respeita_o_sslmode_da_url(string url, SslMode esperado) =>
        Assert.Equal(esperado, new NpgsqlConnectionStringBuilder(Conexao.Normalizar(url)).SslMode);

    [Fact]
    public void Mantem_a_conexao_que_ja_esta_no_formato_do_npgsql()
    {
        const string local = "Host=localhost;Port=5432;Database=pulso;Username=pulso;Password=pulso";

        Assert.Equal(local, Conexao.Normalizar(local));
    }
}
