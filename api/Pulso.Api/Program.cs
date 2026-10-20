using FluentValidation;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Pulso.Api.Acesso;
using Pulso.Api.Agenda;
using Pulso.Api.Atendimento;
using Pulso.Api.Faturamento;
using Pulso.Api.Pacientes;
using Pulso.Api.Profissionais;
using Pulso.Api.Shared;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<PulsoDbContext>(options =>
    options.UseNpgsql(Conexao.Normalizar(builder.Configuration.GetConnectionString("Pulso"))));

// As chaves que assinam o login ficam no banco. Sem isso, cada vez que o servidor gratuito
// dorme e acorda, todo mundo seria deslogado.
builder.Services.AddDataProtection().PersistKeysToDbContext<PulsoDbContext>();

builder.Services.AddIdentityApiEndpoints<Usuario>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<PulsoDbContext>();

builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Perfis.PodeAgendar, p => p.RequireRole(Perfis.Admin, Perfis.Recepcao));
builder.Services.AddProblemDetails();

builder.Services.Configure<Clinica>(builder.Configuration.GetSection("Clinica"));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<AgendaService>();
builder.Services.AddSingleton<Painel>();
builder.Services.AddSignalR();
builder.Services.AddSingleton<ValidadorTiss>();
builder.Services.AddScoped<FaturamentoService>();
builder.Services.AddScoped<IValidator<Finalizar>, FinalizarValidator>();
builder.Services.AddScoped<IValidator<PacienteEntrada>, PacienteEntradaValidator>();
builder.Services.AddScoped<IValidator<MarcarConsulta>, MarcarConsultaValidator>();

var origens = builder.Configuration.GetSection("Cors:Origens").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.WithOrigins(origens).AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

// Usada pelo front para "acordar" a API e pela hospedagem para saber se está no ar.
app.MapGet("/saude", async (PulsoDbContext db) =>
    await db.Database.CanConnectAsync()
        ? Results.Ok(new { status = "ok" })
        : Results.Problem("Banco de dados indisponível.", statusCode: StatusCodes.Status503ServiceUnavailable));

app.MapAcesso();
app.MapPacientes();
app.MapProfissionais();
app.MapAgenda();
app.MapAtendimento();
app.MapFaturamento();

await PrepararBancoAsync(app);

app.Run();

static async Task PrepararBancoAsync(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<PulsoDbContext>();
    await db.Database.MigrateAsync();

    var senhaDemo = app.Configuration["Demo:Senha"];
    if (!string.IsNullOrWhiteSpace(senhaDemo))
        await DadosDemo.CriarAsync(scope.ServiceProvider, senhaDemo);
}

public partial class Program;
