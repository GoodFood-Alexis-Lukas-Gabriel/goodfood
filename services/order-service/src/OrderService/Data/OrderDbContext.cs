using OrderService.Domain;
using OrderService.Messaging;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace OrderService.Data;

public class OrderDbContext(DbContextOptions<OrderDbContext> options) : DbContext(options)
{
    /// <summary>Index unique (client, clé d'idempotence) : sa violation signale une création déjà faite.</summary>
    public const string IdempotencyIndexName = "ux_orders_customer_id_idempotency_key";

    public DbSet<Order> Orders => Set<Order>();

    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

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

            // Restaurant et adresses figés à la commande, dans les colonnes de la table orders.
            // Types possédés plutôt que complexes : le fournisseur en mémoire des tests ne gère pas
            // les types complexes (KeyNotFoundException à la lecture).
            order.Property(o => o.RestaurantName).HasMaxLength(OrderLimits.MaxRestaurantNameLength);
            order.OwnsOne(o => o.PickupAddress, ConfigureAddress);
            order.OwnsOne(o => o.DeliveryAddress, ConfigureAddress);
            order.Navigation(o => o.PickupAddress).IsRequired();
            order.Navigation(o => o.DeliveryAddress).IsRequired();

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
                    "ck_orders_delivery_address_country",
                    $"delivery_address_country IN ({string.Join(", ", PostalAddress.FranchiseCountries.Order().Select(code => $"'{code}'"))})");
                t.HasCheckConstraint(
                    "ck_orders_status_known",
                    $"status IN ({string.Join(", ", OrderStatusCodes.All.Select(code => $"'{code}'"))})");
            });
        });

        static void ConfigureAddress(OwnedNavigationBuilder<Order, PostalAddress> address)
        {
            address.Property(a => a.Street).HasMaxLength(OrderLimits.MaxStreetLength);
            address.Property(a => a.PostalCode).HasMaxLength(OrderLimits.MaxPostalCodeLength);
            address.Property(a => a.City).HasMaxLength(OrderLimits.MaxCityLength);
            address.Property(a => a.Country).HasMaxLength(OrderLimits.CountryCodeLength).IsFixedLength();
            address.Property(a => a.Instructions).HasMaxLength(OrderLimits.MaxInstructionsLength);
        }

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

        modelBuilder.Entity<OutboxMessage>(outbox =>
        {
            outbox.ToTable("outbox_messages");
            outbox.Property(m => m.Id).ValueGeneratedNever();
            outbox.Property(m => m.Exchange).HasMaxLength(100);
            outbox.Property(m => m.RoutingKey).HasMaxLength(100);
            outbox.Property(m => m.EventType).HasMaxLength(100);
            outbox.Property(m => m.Body).HasColumnType("jsonb");

            // Le publieur ne lit que les messages pas encore partis, du plus ancien au plus récent.
            outbox.HasIndex(m => m.OccurredAt)
                .HasDatabaseName("ix_outbox_messages_unpublished")
                .HasFilter("published_at IS NULL");
        });

        modelBuilder.Entity<ProcessedMessage>(processed =>
        {
            processed.ToTable("processed_messages");
            // La clé primaire sur eventId empêche de traiter deux fois le même message, même en parallèle.
            processed.HasKey(m => m.EventId);
            processed.Property(m => m.EventId).ValueGeneratedNever();
            processed.Property(m => m.EventType).HasMaxLength(100);
        });
    }
}
