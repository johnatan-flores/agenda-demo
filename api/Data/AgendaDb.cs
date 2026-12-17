using Agenda.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Agenda.Api.Data;

public class AgendaDb(DbContextOptions<AgendaDb> options) : DbContext(options)
{
    public DbSet<Profissional> Profissionais => Set<Profissional>();
    public DbSet<Servico> Servicos => Set<Servico>();
    public DbSet<Agendamento> Agendamentos => Set<Agendamento>();
    public DbSet<Bloqueio> Bloqueios => Set<Bloqueio>();
    public DbSet<Configuracao> Configuracoes => Set<Configuracao>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Profissional>(e =>
        {
            e.Property(x => x.Nome).HasMaxLength(60);
            e.Property(x => x.Especialidade).HasMaxLength(80);
            e.Property(x => x.Categorias).HasMaxLength(120);
            e.Property(x => x.Cor).HasMaxLength(9);
        });
        b.Entity<Servico>(e =>
        {
            e.Property(x => x.Categoria).HasMaxLength(40);
            e.Property(x => x.Nome).HasMaxLength(60);
            e.Property(x => x.Descricao).HasMaxLength(120);
            e.Property(x => x.Preco).HasPrecision(10, 2);
        });
        b.Entity<Agendamento>(e =>
        {
            e.Property(x => x.Codigo).HasMaxLength(8);
            e.HasIndex(x => x.Codigo).IsUnique();
            e.Property(x => x.ClienteNome).HasMaxLength(60);
            e.Property(x => x.ClienteWhatsapp).HasMaxLength(13);
            e.Property(x => x.Preco).HasPrecision(10, 2);
            e.Property(x => x.Inicio).HasColumnType("timestamp without time zone");
            e.Property(x => x.Fim).HasColumnType("timestamp without time zone");
            e.Property(x => x.CriadoEm).HasColumnType("timestamp without time zone");
            e.HasIndex(x => new { x.ProfissionalId, x.Inicio });
        });
        b.Entity<Bloqueio>(e =>
        {
            e.Property(x => x.Motivo).HasMaxLength(80);
            e.Property(x => x.Inicio).HasColumnType("timestamp without time zone");
            e.Property(x => x.Fim).HasColumnType("timestamp without time zone");
        });
        b.Entity<Configuracao>(e =>
        {
            e.HasKey(x => x.Chave);
            e.Property(x => x.Chave).HasMaxLength(40);
            e.Property(x => x.Valor).HasMaxLength(200);
        });
    }
}
