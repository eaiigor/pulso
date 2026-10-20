using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pulso.Api.Agenda;
using Pulso.Api.Pacientes;
using Pulso.Api.Profissionais;

namespace Pulso.Api.Shared;

/// <summary>
/// Cria os dados de demonstração (todos fictícios): perfis, usuários, convênios, profissionais,
/// pacientes e algumas consultas. Roda na subida da API e só cria o que ainda não existe.
/// </summary>
public static class DadosDemo
{
    public static readonly (string Email, string Nome, string Perfil)[] Usuarios =
    [
        ("admin@pulso.demo", "Ana Admin", Perfis.Admin),
        ("recepcao@pulso.demo", "Rita Recepção", Perfis.Recepcao),
        ("medico@pulso.demo", "Dr. Paulo Prado", Perfis.Profissional),
    ];

    // Nome, início dos dígitos do CPF (os verificadores são calculados), nascimento, telefone.
    private static readonly (string Nome, string Cpf9, DateOnly Nascimento, string Telefone)[] Pacientes =
    [
        ("Beatriz Andrade", "529982247", new(1988, 3, 14), "11987650101"),
        ("Carlos Eduardo Lima", "153509460", new(1975, 11, 2), "11987650102"),
        ("Fernanda Souza", "714602380", new(1992, 7, 21), "11987650103"),
        ("Gustavo Martins", "283746510", new(1969, 1, 9), "11987650104"),
        ("Helena Costa", "620194837", new(2015, 9, 30), "11987650105"),
        ("João Pedro Ribeiro", "905318264", new(2001, 5, 17), "11987650106"),
        ("Larissa Mendes", "418257093", new(1996, 12, 3), "11987650107"),
        ("Marcos Vinícius Alves", "362915748", new(1958, 4, 25), "11987650108"),
    ];

    public static async Task CriarAsync(IServiceProvider services, string senha)
    {
        await CriarUsuariosAsync(services, senha);

        var db = services.GetRequiredService<PulsoDbContext>();
        await CriarCadastrosAsync(db, services.GetRequiredService<UserManager<Usuario>>());
        await CriarConsultasAsync(db, services.GetRequiredService<IOptions<Clinica>>().Value, services.GetRequiredService<TimeProvider>());
    }

    private static async Task CriarUsuariosAsync(IServiceProvider services, string senha)
    {
        var perfis = services.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var perfil in Perfis.Todos)
        {
            if (!await perfis.RoleExistsAsync(perfil))
                await perfis.CreateAsync(new IdentityRole(perfil));
        }

        var usuarios = services.GetRequiredService<UserManager<Usuario>>();
        foreach (var (email, nome, perfil) in Usuarios)
        {
            if (await usuarios.FindByEmailAsync(email) is not null)
                continue;

            var usuario = new Usuario { UserName = email, Email = email, EmailConfirmed = true, Nome = nome };
            var criado = await usuarios.CreateAsync(usuario, senha);
            if (!criado.Succeeded)
                throw new InvalidOperationException($"Não foi possível criar {email}: {string.Join("; ", criado.Errors.Select(e => e.Description))}");

            await usuarios.AddToRoleAsync(usuario, perfil);
        }
    }

    private static async Task CriarCadastrosAsync(PulsoDbContext db, UserManager<Usuario> usuarios)
    {
        if (!await db.Convenios.AnyAsync())
        {
            db.Convenios.AddRange(
                new Convenio { Nome = "Particular" },
                new Convenio { Nome = "Saúde Mais", RegistroAns = "999901" },
                new Convenio { Nome = "Vida Plena", RegistroAns = "999902" });
            await db.SaveChangesAsync();
        }

        if (!await db.Profissionais.AnyAsync())
        {
            var medico = await usuarios.FindByEmailAsync("medico@pulso.demo");
            db.Profissionais.AddRange(
                new Profissional { Nome = "Dr. Paulo Prado", Especialidade = "Clínica médica", NumeroConselho = "100001", UfConselho = "SP", Sala = "Consultório 1", Cbo = "225125", UsuarioId = medico?.Id },
                new Profissional { Nome = "Dra. Lúcia Matos", Especialidade = "Cardiologia", NumeroConselho = "100002", UfConselho = "SP", Sala = "Consultório 2", Cbo = "225120" });
            await db.SaveChangesAsync();
        }

        // Bancos criados antes das Fases 3 e 4 não tinham sala nem CBO: completa.
        var incompletos = await db.Profissionais.Where(p => p.Sala == "" || p.Cbo == "").OrderBy(p => p.Nome).ToListAsync();
        for (var n = 0; n < incompletos.Count; n++)
        {
            if (incompletos[n].Sala == "") incompletos[n].Sala = $"Consultório {n + 1}";
            if (incompletos[n].Cbo == "") incompletos[n].Cbo = incompletos[n].Especialidade == "Cardiologia" ? "225120" : "225125";
        }
        await db.SaveChangesAsync();

        if (!await db.Pacientes.AnyAsync())
        {
            var convenios = await db.Convenios.OrderBy(c => c.Nome).ToListAsync();
            var i = 0;
            foreach (var (nome, cpf9, nascimento, telefone) in Pacientes)
            {
                var convenio = convenios[i % convenios.Count];
                var cpf10 = cpf9 + Cpf.Digito(cpf9);
                db.Pacientes.Add(new Paciente
                {
                    Nome = nome,
                    Cpf = cpf10 + Cpf.Digito(cpf10),
                    DataNascimento = nascimento,
                    Telefone = telefone,
                    ConvenioId = convenio.Id,
                    Carteirinha = convenio.RegistroAns is null ? null : $"{convenio.RegistroAns}{1000 + i:D6}",
                    Plano = convenio.RegistroAns is null ? null : (i % 2 == 0 ? "Essencial" : "Completo"),
                });
                i++;
            }
            await db.SaveChangesAsync();
        }
    }

    /// <summary>
    /// Se não houver consulta de hoje em diante, marca algumas para hoje e amanhã.
    /// Assim a demo nunca abre com a agenda vazia.
    /// </summary>
    private static async Task CriarConsultasAsync(PulsoDbContext db, Clinica clinica, TimeProvider relogio)
    {
        var hoje = clinica.Hoje(relogio);
        var inicioDeHoje = clinica.NoFuso(hoje, TimeOnly.MinValue).ToUniversalTime();
        if (await db.Agendamentos.AnyAsync(a => a.Inicio >= inicioDeHoje))
            return;

        var pacientes = await db.Pacientes.OrderBy(p => p.Nome).Select(p => p.Id).ToListAsync();
        var profissionais = await db.Profissionais.OrderBy(p => p.Nome).Select(p => p.Id).ToListAsync();
        var agora = relogio.GetUtcNow();

        // Pega horários alternados (um sim, um não) nos próximos dois dias, só os que ainda não passaram.
        var horarios = new[] { hoje, hoje.AddDays(1) }
            .SelectMany(dia => clinica.Horarios(dia).Where((_, n) => n % 2 == 0))
            .Where(h => h > agora)
            .Take(10)
            .ToList();

        for (var n = 0; n < horarios.Count; n++)
        {
            db.Agendamentos.Add(new Agendamento
            {
                PacienteId = pacientes[n % pacientes.Count],
                ProfissionalId = profissionais[n % profissionais.Count],
                Inicio = horarios[n].ToUniversalTime(),
                CriadoEm = agora,
            });
        }
        await db.SaveChangesAsync();
    }
}
