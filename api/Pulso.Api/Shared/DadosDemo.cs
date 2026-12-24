using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Pulso.Api.Agenda;
using Pulso.Api.Faturamento;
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
        await CriarConsultasAsync(db, services.GetRequiredService<IOptions<Clinica>>().Value, services.GetRequiredService<TimeProvider>(),
            services.GetRequiredService<FaturamentoService>());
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
    /// Garante consultas hoje e amanhã. Roda a cada subida da API (no Render grátis ela sobe de novo
    /// sempre que acorda), então cada dia novo ganha a sua agenda: a demo nunca abre vazia.
    /// </summary>
    private static async Task CriarConsultasAsync(PulsoDbContext db, Clinica clinica, TimeProvider relogio, FaturamentoService faturamento)
    {
        var hoje = clinica.Hoje(relogio);
        var agora = relogio.GetUtcNow();
        var pacientes = await db.Pacientes.OrderBy(p => p.Nome).Select(p => p.Id).ToListAsync();
        var profissionais = await db.Profissionais.OrderBy(p => p.Nome).Select(p => p.Id).ToListAsync();

        // Quem está na fila é do profissional que tem login e de convênio: assim, entrando como Profissional,
        // dá para chamar, finalizar e ver a guia TISS sair a qualquer hora.
        var comLogin = await db.Profissionais.Where(p => p.UsuarioId != null).Select(p => p.Id).FirstOrDefaultAsync();
        var deConvenio = await db.Pacientes.Where(p => p.Convenio.RegistroAns != null && p.Carteirinha != null)
            .OrderBy(p => p.Nome).Select(p => p.Id).ToListAsync();
        var atendidosHoje = new List<Agendamento>();

        // Hoje: o dia inteiro, em horários alternados (um sim, um não), mesmo os que já passaram.
        // Dos que já passaram, os dois últimos estão na fila esperando e os anteriores já foram atendidos.
        // Assim quem abre a demo a qualquer hora vê agenda, fila e atendimentos.
        // O dia só é pulado se já começou (alguém atendido ou na fila): as consultas que ficaram marcadas
        // na véspera não contam, e as que caem num desses horários são aproveitadas em vez de duplicadas.
        var (inicioHoje, fimHoje) = LimitesDoDia(clinica, hoje);
        var doDia = await db.Agendamentos.Where(a => a.Inicio >= inicioHoje && a.Inicio < fimHoje).ToListAsync();
        if (!doDia.Any(a => a.Status != StatusAgendamento.Marcado && a.Status != StatusAgendamento.Cancelado))
        {
            var horarios = clinica.Horarios(hoje).Where((_, n) => n % 2 == 0).ToList();
            var passados = horarios.Count(h => h <= agora);
            for (var n = 0; n < horarios.Count; n++)
            {
                var naFila = n < passados && n >= passados - 2;
                var inicio = horarios[n].ToUniversalTime();
                var noHorario = doDia.Where(a => a.Inicio == inicio && a.Status == StatusAgendamento.Marcado).ToList();
                var existente = (naFila ? noHorario.FirstOrDefault(a => a.ProfissionalId == comLogin) : null) ?? noHorario.FirstOrDefault();
                var consulta = existente ?? NovaConsulta(pacientes[n % pacientes.Count], profissionais[n % profissionais.Count], horarios[n], agora);
                if (naFila)
                {
                    if (comLogin != Guid.Empty) consulta.ProfissionalId = comLogin;
                    if (deConvenio.Count > 0) consulta.PacienteId = deConvenio[(passados - n - 1) % deConvenio.Count];
                    consulta.Status = StatusAgendamento.Chegou;
                    consulta.ChegouEm = agora.AddMinutes(-10 * (passados - n));   // chegaram há 10 e 20 minutos
                }
                else if (n < passados)
                {
                    consulta.Status = StatusAgendamento.Atendido;
                    consulta.ChegouEm = horarios[n].AddMinutes(-10).ToUniversalTime();
                    consulta.AtendidoEm = horarios[n].AddMinutes(clinica.MinutosPorConsulta).ToUniversalTime();
                    consulta.Anotacao = "Consulta de rotina. Paciente sem queixas, orientado a retornar em 6 meses.";
                    atendidosHoje.Add(consulta);
                }
                if (existente is null) db.Agendamentos.Add(consulta);
            }
        }

        // Amanhã: algumas consultas marcadas, para a agenda não acabar hoje.
        var amanha = hoje.AddDays(1);
        if (!await TemConsultaNoDiaAsync(db, clinica, amanha))
        {
            var horarios = clinica.Horarios(amanha).Where((_, n) => n % 2 == 0).Take(4).ToList();
            for (var n = 0; n < horarios.Count; n++)
                db.Agendamentos.Add(NovaConsulta(pacientes[(n + 3) % pacientes.Count], profissionais[n % profissionais.Count], horarios[n], agora));
        }

        await db.SaveChangesAsync();

        // Atendidos de convênio geram guia, como no atendimento de verdade: o Faturamento já abre com guias.
        foreach (var id in atendidosHoje.Select(a => a.Id))
        {
            var consulta = await db.Agendamentos
                .Include(a => a.Paciente).ThenInclude(p => p.Convenio)
                .Include(a => a.Profissional)
                .FirstAsync(a => a.Id == id);
            if (FaturamentoService.PendenciaParaGuia(consulta) is null && await faturamento.GerarAsync(consulta) is { } guia)
            {
                db.Guias.Add(guia);
                await db.SaveChangesAsync();   // uma por vez: a guia seguinte vê esta consulta como já atendida
            }
        }
    }

    private static Task<bool> TemConsultaNoDiaAsync(PulsoDbContext db, Clinica clinica, DateOnly dia)
    {
        var (inicio, fim) = LimitesDoDia(clinica, dia);
        return db.Agendamentos.AnyAsync(a => a.Inicio >= inicio && a.Inicio < fim);
    }

    /// <summary>Começo e fim do dia no fuso da clínica, em UTC (o Postgres só aceita UTC).</summary>
    private static (DateTimeOffset Inicio, DateTimeOffset Fim) LimitesDoDia(Clinica clinica, DateOnly dia) =>
        (clinica.NoFuso(dia, TimeOnly.MinValue).ToUniversalTime(), clinica.NoFuso(dia.AddDays(1), TimeOnly.MinValue).ToUniversalTime());

    private static Agendamento NovaConsulta(Guid paciente, Guid profissional, DateTimeOffset inicio, DateTimeOffset agora) => new()
    {
        PacienteId = paciente,
        ProfissionalId = profissional,
        Inicio = inicio.ToUniversalTime(),
        CriadoEm = agora,
    };
}
