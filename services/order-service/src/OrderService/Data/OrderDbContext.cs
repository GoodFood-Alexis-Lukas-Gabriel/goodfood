using OrderService.Domain;
using Microsoft.EntityFrameworkCore;

namespace OrderService.Data;

public class OrderDbContext(DbContextOptions<OrderDbContext> options) : DbContext(options)
{
    /// <summary>Index unique (client, clé d'idempotence) : sa violation signale une création déjà faite.</summary>
    public const string IdempotencyIndexName = "ux_orders_customer_id_idempotency_key";

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Les noms de colonnes des contraintes ci-dessous viennent de la convention snake_case (OrderDatabase).
        modelBuilder.Entity<Order>(order =>
        {
            order.Property(o => o.CustomerId).HasMaxLength(OrderLimits.MaxCustomerIdLength);

            // Statut écrit en clair (« PENDING_PAYMENT ») : lisible en base et dans les logs SQL.
            order.Property(o => o.Status)
                .HasConversion(status => OrderStatusCodes.ToCode(status), code => OrderStatusCodes.Parse(code))
                .HasMaxLength(OrderStatusCodes.MaxLength);

            // numeric : pas d'arrondi de flottant sur des euros.
            order.Property(o => o.TotalAmount).HasPrecision(OrderLimits.TotalPrecision, OrderLimits.PriceScale);

            // Les commandes d'un client, des plus récentes aux plus anciennes (GET /customers/{id}/orders, GF-38).
            order.HasIndex(o => new { o.CustomerId, o.CreatedAt });

            // Une clé d'idempotence ne crée qu'une commande par client, même sous deux requêtes simultanées.
            order.Property(o => o.IdempotencyKey).HasMaxLength(OrderIdempotency.MaxKeyLength);
            order.Property(o => o.RequestFingerprint).HasMaxLength(OrderIdempotency.FingerprintLength).IsFixedLength();
            order.HasIndex(o => new { o.CustomerId, o.IdempotencyKey })
                .IsUnique()
                .HasDatabaseName(IdempotencyIndexName)
                .HasFilter("idempotency_key IS NOT NULL");

            order.HasMany(o => o.Items)
                .WithOne()
                .HasForeignKey(i => i.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            order.ToTable(t =>
            {
                t.HasCheckConstraint("ck_orders_total_amount_positive", "total_amount > 0");
                t.HasCheckConstraint(
                    "ck_orders_status_known",
                    $"status IN ({string.Join(", ", OrderStatusCodes.All.Select(code => $"'{code}'"))})");
            });
        });

        modelBuilder.Entity<OrderItem>(item =>
        {
            item.Property(i => i.ProductName).HasMaxLength(OrderLimits.MaxProductNameLength);
            item.Property(i => i.UnitPrice).HasPrecision(OrderLimits.UnitPricePrecision, OrderLimits.PriceScale);

            // Un article apparaît au plus une fois dans une commande : les quantités sont regroupées.
            item.HasIndex(i => new { i.OrderId, i.MenuItemId }).IsUnique();

            item.ToTable(t =>
            {
                t.HasCheckConstraint("ck_order_items_unit_price_positive", "unit_price > 0");
                t.HasCheckConstraint("ck_order_items_quantity_range", $"quantity BETWEEN 1 AND {OrderLimits.MaxQuantity}");
            });
        });
    }
}
