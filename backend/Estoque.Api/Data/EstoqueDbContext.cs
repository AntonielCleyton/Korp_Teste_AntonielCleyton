using Estoque.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Estoque.Api.Data;

public class EstoqueDbContext : DbContext
{
    public EstoqueDbContext(DbContextOptions<EstoqueDbContext> options)
        : base(options) { }

    public DbSet<Produto> Produtos => Set<Produto>();
    public DbSet<BaixaProcessada> BaixasProcessadas => Set<BaixaProcessada>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Produto>(produto =>
        {
            produto.HasKey(p => p.Id);

            produto.Property(p => p.Codigo)
                   .IsRequired()
                   .HasMaxLength(50);

            produto.Property(p => p.Descricao)
                   .IsRequired()
                   .HasMaxLength(200);

            produto.HasIndex(p => p.Codigo).IsUnique();
        });

        modelBuilder.Entity<BaixaProcessada>(baixa =>
        {
            baixa.HasKey(b => b.Id);

            baixa.Property(b => b.Chave)
                 .IsRequired()
                 .HasMaxLength(100);

            baixa.HasIndex(b => b.Chave).IsUnique();
        });
    }
}