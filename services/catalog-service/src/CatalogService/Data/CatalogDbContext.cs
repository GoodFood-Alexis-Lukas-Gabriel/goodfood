using CatalogService.Domain;
using Microsoft.EntityFrameworkCore;

namespace CatalogService.Data;

public class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public DbSet<Restaurant> Restaurants => Set<Restaurant>();

    public DbSet<Product> Products => Set<Product>();

    public DbSet<MenuItem> MenuItems => Set<MenuItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Restaurant>(restaurant =>
        {
            restaurant.Property(r => r.Name).HasMaxLength(120);
            restaurant.Property(r => r.Address).HasMaxLength(200);
            restaurant.Property(r => r.City).HasMaxLength(80);
        });

        modelBuilder.Entity<Product>(product =>
        {
            product.Property(p => p.Name).HasMaxLength(120);
            product.Property(p => p.Description).HasMaxLength(500);
            product.Property(p => p.Category).HasMaxLength(60);
        });

        modelBuilder.Entity<MenuItem>(menuItem =>
        {
            // Deux décimales suffisent pour un prix en euros ; numeric évite les arrondis du flottant.
            menuItem.Property(m => m.Price).HasPrecision(10, 2);

            // Un produit apparaît au plus une fois sur la carte d'un restaurant.
            menuItem.HasIndex(m => new { m.RestaurantId, m.ProductId }).IsUnique();

            menuItem.HasOne(m => m.Restaurant)
                .WithMany(r => r.MenuItems)
                .HasForeignKey(m => m.RestaurantId)
                .OnDelete(DeleteBehavior.Cascade);

            // Un produit encore présent sur une carte ne peut pas être supprimé.
            menuItem.HasOne(m => m.Product)
                .WithMany()
                .HasForeignKey(m => m.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            // Le nom de colonne « price » vient de la convention snake_case (CatalogDatabase).
            menuItem.ToTable(t => t.HasCheckConstraint("ck_menu_items_price_positive", "price > 0"));
        });
    }
}
