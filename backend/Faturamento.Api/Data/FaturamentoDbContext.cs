using Faturamento.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Faturamento.Api.Data;

public class FaturamentoDbContext : DbContext
{
    public FaturamentoDbContext(DbContextOptions<FaturamentoDbContext> options)
        : base(options) { }

    public DbSet<NotaFiscal> NotasFiscais => Set<NotaFiscal>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<int>("numero_nota_fiscal")
                    .StartsAt(1)
                    .IncrementsBy(1);

        modelBuilder.Entity<NotaFiscal>(nota =>
        {
            nota.HasKey(n => n.Id);

            nota.Property(n => n.Numero)
                .HasDefaultValueSql("nextval('numero_nota_fiscal')");

            nota.HasIndex(n => n.Numero).IsUnique();

            nota.Property(n => n.Status)
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsRequired();

            nota.HasMany(n => n.Itens)
                .WithOne()
                .HasForeignKey(i => i.NotaFiscalId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<NotaFiscalItem>(item =>
        {

            item.ToTable("NotasFiscaisItens");

            item.HasKey(i => i.Id);

            item.Property(i => i.ProdutoCodigo)
                .IsRequired()
                .HasMaxLength(50);

            item.Property(i => i.ProdutoDescricao)
                .IsRequired()
                .HasMaxLength(200);
        });
    }
}