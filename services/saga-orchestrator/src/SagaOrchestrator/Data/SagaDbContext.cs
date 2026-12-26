using Microsoft.EntityFrameworkCore;
using SagaOrchestrator.Domain;
using SagaOrchestrator.Messaging;

namespace SagaOrchestrator.Data;

public class SagaDbContext(DbContextOptions<SagaDbContext> options) : DbContext(options)
{
    /// <summary>Index des sagas à surveiller, par échéance : le relevé des délais dépassés le lit (GF-42).</summary>
    public const string DeadlineIndexName = "ix_order_sagas_deadline";

    /// <summary>Même précision que le total d'une commande dans Order Service (numeric(14,2)).</summary>
    public const int AmountPrecision = 14;
    public const int AmountScale = 2;

    /// <summary>Longueur d'une devise ISO 4217 (« EUR »).</summary>
    public const int CurrencyLength = 3;

    /// <summary>Longueur maximale du correlationId, celle de l'enveloppe (apis/events/envelope.v1.schema.json).</summary>
    public const int MaxCorrelationIdLength = 100;

    public DbSet<OrderSaga> Sagas => Set<OrderSaga>();

    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    public DbSet<ProcessedMessage> ProcessedMessages => Set<ProcessedMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Les noms de colonnes des contraintes ci-dessous viennent de la convention snake_case (SagaDatabase).
        modelBuilder.Entity<OrderSaga>(saga =>
        {
            saga.ToTable("order_sagas");

            // Une Saga par commande : orderId est la clé de corrélation de tous les messages.
            saga.HasKey(s => s.OrderId);
            saga.Property(s => s.OrderId).ValueGeneratedNever();

            // État écrit en clair (« PAYMENT_PENDING ») : lisible en base et dans les logs SQL.
            saga.Property(s => s.State)
                .HasConversion(state => SagaStateCodes.ToCode(state), code => SagaStateCodes.Parse(code))
                .HasMaxLength(SagaStateCodes.MaxLength);

            saga.Property(s => s.CorrelationId).HasMaxLength(MaxCorrelationIdLength);
            saga.Property(s => s.Amount).HasPrecision(AmountPrecision, AmountScale);
            saga.Property(s => s.Currency).HasMaxLength(CurrencyLength).IsFixedLength();
            saga.Property(s => s.FailureReason).HasMaxLength(SagaFailures.MaxLength);

            // Nom du restaurant et adresses, recopiés d'OrderPlaced vers CreateDelivery sans être lus :
            // un document jsonb, sans recopier ici les bornes d'une adresse (dette DL-15).
            saga.ComplexProperty(s => s.Delivery, delivery =>
            {
                delivery.ToJson();
                delivery.ComplexProperty(d => d.PickupAddress);
                delivery.ComplexProperty(d => d.DeliveryAddress);
            });

            saga.HasIndex(s => s.Deadline)
                .HasDatabaseName(DeadlineIndexName)
                .HasFilter("deadline IS NOT NULL");

            saga.ToTable(t =>
            {
                t.HasCheckConstraint(
                    "ck_order_sagas_state_known",
                    $"state IN ({string.Join(", ", SagaStateCodes.All.Select(code => $"'{code}'"))})");
                t.HasCheckConstraint("ck_order_sagas_amount_positive", "amount > 0");
                t.HasCheckConstraint("ck_order_sagas_attempt_not_negative", "attempt >= 0");
            });
        });

        modelBuilder.Entity<OutboxMessage>(message =>
        {
            message.ToTable("outbox_messages");
            message.Property(m => m.Id).ValueGeneratedNever();
            message.Property(m => m.Exchange).HasMaxLength(100);
            message.Property(m => m.RoutingKey).HasMaxLength(100);
            message.Property(m => m.EventType).HasMaxLength(50);

            // Les messages à publier, du plus ancien au plus récent (OutboxPublisher).
            message.HasIndex(m => m.OccurredAt).HasFilter("published_at IS NULL");
        });

        modelBuilder.Entity<ProcessedMessage>(processed =>
        {
            processed.ToTable("processed_messages");
            // La clé primaire sur eventId empêche de traiter deux fois le même message, même en parallèle.
            processed.HasKey(m => m.EventId);
            processed.Property(m => m.EventId).ValueGeneratedNever();
            processed.Property(m => m.EventType).HasMaxLength(50);
        });
    }
}
