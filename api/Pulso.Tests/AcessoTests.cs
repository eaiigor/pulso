using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Pulso.Api.Acesso;

namespace Pulso.Tests;

public class AcessoTests(PulsoApiFactory api) : IClassFixture<PulsoApiFactory>
{
    private readonly HttpClient _cliente = api.CreateClient();

    [Fact]
    public async Task Saude_responde_ok_quando_o_banco_esta_no_ar()
    {
        var resposta = await _cliente.GetAsync("/saude");

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
    }

    [Fact]
    public async Task Login_com_usuario_demo_devolve_token()
    {
        var token = await EntrarAsync("recepcao@pulso.demo", PulsoApiFactory.SenhaDemo);

        Assert.False(string.IsNullOrWhiteSpace(token));
    }

    [Fact]
    public async Task Login_com_senha_errada_e_recusado()
    {
        var resposta = await _cliente.PostAsJsonAsync("/auth/login", new { email = "recepcao@pulso.demo", password = "senha-errada" });

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Me_devolve_nome_e_perfil_do_usuario_logado()
    {
        var token = await EntrarAsync("medico@pulso.demo", PulsoApiFactory.SenhaDemo);
        var pedido = new HttpRequestMessage(HttpMethod.Get, "/auth/me");
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

        var resposta = await _cliente.SendAsync(pedido);
        var usuario = await resposta.Content.ReadFromJsonAsync<UsuarioLogado>();

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        Assert.Equal("Dr. Paulo Prado", usuario!.Nome);
        Assert.Contains("profissional", usuario.Perfis);
    }

    [Fact]
    public async Task Me_sem_login_e_recusado()
    {
        var resposta = await _cliente.GetAsync("/auth/me");

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Cadastro_publico_fica_fechado()
    {
        var resposta = await _cliente.PostAsJsonAsync("/auth/register", new { email = "novo@teste.com", password = "Qualquer@123" });

        Assert.Equal(HttpStatusCode.NotFound, resposta.StatusCode);
    }

    private async Task<string> EntrarAsync(string email, string senha)
    {
        var resposta = await _cliente.PostAsJsonAsync("/auth/login", new { email, password = senha });
        resposta.EnsureSuccessStatusCode();
        var corpo = await resposta.Content.ReadFromJsonAsync<RespostaLogin>();
        return corpo!.AccessToken;
    }

    private record RespostaLogin(string AccessToken);
}
