using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Time.Testing;
using Testcontainers.PostgreSql;

namespace Pulso.Tests;

/// <summary>
/// Sobe a API de verdade com um Postgres em container, criado só para os testes.
/// O relógio fica parado numa segunda-feira, 04/03/2030, às 09:05 (horário de Brasília),
/// para os horários da agenda serem sempre os mesmos.
/// </summary>
public class PulsoApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string SenhaDemo = "Teste@demo1";
    public static readonly DateTimeOffset Agora = new(2030, 3, 4, 9, 5, 0, TimeSpan.FromHours(-3));

    /// <summary>Momento em que o relógio da API fica parado. Uma fábrica filha pode trocar.</summary>
    protected virtual DateTimeOffset Relogio => Agora;

    private readonly PostgreSqlContainer _banco = new PostgreSqlBuilder("postgres:17-alpine").Build();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting("ConnectionStrings:Pulso", _banco.GetConnectionString());
        builder.UseSetting("Demo:Senha", SenhaDemo);
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            // O relógio real devolve sempre UTC; o falso precisa fazer o mesmo.
            services.AddSingleton<TimeProvider>(new FakeTimeProvider(Relogio.ToUniversalTime()));
        });
    }

    /// <summary>Cliente HTTP já logado com um dos usuários de demonstração.</summary>
    public async Task<HttpClient> ClienteLogadoAsync(string email)
    {
        var cliente = CreateClient();
        var resposta = await cliente.PostAsJsonAsync("/auth/login", new { email, password = SenhaDemo });
        resposta.EnsureSuccessStatusCode();
        var token = (await resposta.Content.ReadFromJsonAsync<RespostaLogin>())!.AccessToken;
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return cliente;
    }

    private record RespostaLogin(string AccessToken);

    public Task InitializeAsync() => _banco.StartAsync();

    public new Task DisposeAsync() => _banco.DisposeAsync().AsTask();
}
