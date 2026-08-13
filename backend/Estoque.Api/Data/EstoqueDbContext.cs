using Estoque.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Estoque.Api.Data;

public class EstoqueDbContext : DbContext
{
    public EstoqueDbContext(DbContextOptions<EstoqueDbContext> options)
        : base(options) { }

    public DbSet<Produto> Produtos => Set<Produto>();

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
    }
}