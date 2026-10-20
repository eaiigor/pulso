using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Pulso.Api.Agenda;
using Pulso.Api.Faturamento;
using Pulso.Api.Pacientes;
using Pulso.Api.Profissionais;

namespace Pulso.Api.Shared;

public class PulsoDbContext(DbContextOptions<PulsoDbContext> options) : IdentityDbContext<Usuario>(options), IDataProtectionKeyContext
{
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();
    public DbSet<Paciente> Pacientes => Set<Paciente>();
    public DbSet<Convenio> Convenios => Set<Convenio>();
    public DbSet<Profissional> Profissionais => Set<Profissional>();
    public DbSet<Agendamento> Agendamentos => Set<Agendamento>();
    public DbSet<Guia> Guias => Set<Guia>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<Usuario>().Property(u => u.Nome).HasMaxLength(120);

        builder.Entity<Paciente>(p =>
        {
            p.Property(x => x.Nome).HasMaxLength(120);
            p.Property(x => x.Cpf).HasMaxLength(11);
            p.HasIndex(x => x.Cpf).IsUnique();
            p.Property(x => x.Telefone).HasMaxLength(20);
            p.Property(x => x.Email).HasMaxLength(120);
            p.Property(x => x.Carteirinha).HasMaxLength(30);
            p.Property(x => x.Plano).HasMaxLength(60);
        });

        builder.Entity<Convenio>(c =>
        {
            c.Property(x => x.Nome).HasMaxLength(80);
            c.Property(x => x.RegistroAns).HasMaxLength(6);
            c.Ignore(x => x.Particular);
        });

        builder.Entity<Profissional>(p =>
        {
            p.Property(x => x.Nome).HasMaxLength(120);
            p.Property(x => x.Especialidade).HasMaxLength(80);
            p.Property(x => x.Conselho).HasMaxLength(10);
            p.Property(x => x.NumeroConselho).HasMaxLength(15);
            p.Property(x => x.UfConselho).HasMaxLength(2);
            p.Property(x => x.Cbo).HasMaxLength(6);
        });

        builder.Entity<Agendamento>(a =>
        {
            a.Property(x => x.Status).HasConversion<string>().HasMaxLength(20);
            a.Property(x => x.Observacao).HasMaxLength(500);

            // Um profissional não pode ter duas consultas ativas no mesmo horário.
            // O filtro ignora as canceladas, para o horário voltar a ficar livre.
            a.HasIndex(x => new { x.ProfissionalId, x.Inicio })
                .IsUnique()
                .HasFilter("\"Status\" <> 'Cancelado'");
            a.Property(x => x.Anotacao).HasMaxLength(4000);
        });

        // Número das guias: sequencial e único, controlado pelo próprio banco.
        builder.HasSequence<int>("NumeroGuia").StartsAt(1);
        builder.Entity<Guia>(g =>
        {
            g.HasIndex(x => x.Numero).IsUnique();
            g.HasIndex(x => x.AgendamentoId).IsUnique();   // uma guia por consulta
            g.Property(x => x.Valor).HasPrecision(10, 2);
        });
    }
}
