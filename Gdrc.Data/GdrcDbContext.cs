using Gdrc.Core;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Gdrc.Data;

public class GdrcDbContext : DbContext
{
    public GdrcDbContext(DbContextOptions<GdrcDbContext> options) : base(options) { }

    public DbSet<Socio> Socios => Set<Socio>();
    public DbSet<QuotaAnual> QuotasAnuais => Set<QuotaAnual>();
    public DbSet<Conta> Contas => Set<Conta>();
    public DbSet<Fornecedor> Fornecedores => Set<Fornecedor>();
    public DbSet<Movimento> Movimentos => Set<Movimento>();
    public DbSet<ModalidadeSocio> ModalidadesSocio => Set<ModalidadeSocio>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<Socio>(e =>
        {
            e.HasIndex(x => x.Numero).IsUnique();
            e.Property(x => x.Nome).IsRequired().HasMaxLength(200);
            e.Property(x => x.Estado).HasConversion<string>();
            e.Property(x => x.Cartao).HasConversion<string>().HasDefaultValue(EstadoCartao.Pendente);
            e.Property(x => x.MesEntrada).HasDefaultValue(1);
        });

        b.Entity<QuotaAnual>(e =>
        {
            e.HasKey(x => x.Ano);
            e.Property(x => x.Ano).ValueGeneratedNever();
            e.Property(x => x.MesInicio).HasDefaultValue(1);
        });

        b.Entity<ModalidadeSocio>(e =>
        {
            e.Property(x => x.Modalidade).HasConversion<string>();
            e.HasIndex(x => new { x.SocioId, x.AnoInicio }).IsUnique();   // um registo por sócio e ano
            e.HasOne(x => x.Socio).WithMany(s => s.Modalidades)
                .HasForeignKey(x => x.SocioId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Conta>(e => e.HasIndex(x => x.Nome).IsUnique());
        b.Entity<Fornecedor>(e => e.HasIndex(x => x.Nome).IsUnique());

        b.Entity<Movimento>(e =>
        {
            e.Property(x => x.Tipo).HasConversion<string>();
            e.Property(x => x.Meio).HasConversion<string>();
            e.Property(x => x.Capa).HasConversion<string>();

            e.HasOne(x => x.Conta).WithMany(c => c.Movimentos)
                .HasForeignKey(x => x.ContaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Socio).WithMany(s => s.Pagamentos)
                .HasForeignKey(x => x.SocioId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Fornecedor).WithMany()
                .HasForeignKey(x => x.FornecedorId).OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(x => x.Data);
            e.HasIndex(x => x.TransferenciaId);

            // Nº único por capa E por ano (em SQLite vários NULL são permitidos)
            e.HasIndex(x => new { x.Capa, x.AnoArquivo, x.NumeroArquivo }).IsUnique();

            // Cada número de recibo só existe uma vez por ano (os NULL, dos movimentos sem recibo, são permitidos)
            e.HasIndex(x => new { x.AnoRecibo, x.NumeroRecibo }).IsUnique();
        });

        // Dinheiro guardado em cêntimos (inteiro): sem erros de arredondamento.
        // O SQLite não soma 'decimal' em SQL, por isso as somas fazem-se em memória.
        var centimos = new ValueConverter<decimal, long>(
            v => (long)Math.Round(v * 100m, MidpointRounding.AwayFromZero),
            v => v / 100m);

        foreach (var p in b.Model.GetEntityTypes()
                     .SelectMany(t => t.GetProperties())
                     .Where(p => p.ClrType == typeof(decimal)))
        {
            p.SetValueConverter(centimos);
        }
    }
}