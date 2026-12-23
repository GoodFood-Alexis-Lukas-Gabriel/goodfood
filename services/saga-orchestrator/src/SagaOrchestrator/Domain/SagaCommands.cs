namespace SagaOrchestrator.Domain;

/// <summary>
/// Adresse postale telle que la Saga la reçoit dans OrderPlaced et la recopie dans
/// CreateDelivery (apis/events/address.v1.schema.json). La Saga ne la vérifie pas : Order
/// l'a fait, et le contrat la valide.
/// </summary>
public record PostalAddress(string Street, string? PostalCode, string City, string? Country, string? Instructions = null);

/// <summary>
/// Ce dont Delivery a besoin pour créer la mission, repris tel quel d'OrderPlaced (décision D-22).
/// Propriétés plutôt que constructeur positionnel : EF Core ne passe pas des types complexes
/// (les deux adresses) à un constructeur.
/// </summary>
public record DeliveryRequest
{
    public required string RestaurantName { get; init; }
    public required PostalAddress PickupAddress { get; init; }
    public required PostalAddress DeliveryAddress { get; init; }
}

/// <summary>
/// Commande que la Saga demande d'envoyer. <see cref="CommandId"/> devient l'<c>eventId</c>
/// du message : un nouvel essai garde le même, pour que le destinataire reconnaisse le doublon.
/// </summary>
public abstract record SagaCommand(Guid CommandId);

/// <summary>Vers Payment : prélever le montant de la commande (apis/events/initiate-payment.v1.schema.json).</summary>
public sealed record InitiatePayment(Guid CommandId, decimal Amount, string Currency) : SagaCommand(CommandId);

/// <summary>Vers Delivery : créer la mission (apis/events/create-delivery.v1.schema.json).</summary>
public sealed record CreateDelivery(Guid CommandId, string CustomerId, Guid RestaurantId, DeliveryRequest Delivery) : SagaCommand(CommandId);

/// <summary>Vers Order : annuler la commande (apis/events/cancel-order.v1.schema.json).</summary>
public sealed record CancelOrder(Guid CommandId, string Reason) : SagaCommand(CommandId);

/// <summary>Vers Order : la commande est livrée (apis/events/complete-order.v1.schema.json).</summary>
public sealed record CompleteOrder(Guid CommandId) : SagaCommand(CommandId);

/// <summary>Raisons écrites dans <c>CancelOrder</c> et dans la Saga quand elle échoue.</summary>
public static class SagaFailures
{
    /// <summary>Payment a répondu PaymentFailed (refus, ou indisponible après ses propres essais).</summary>
    public const string PaymentFailed = "PAYMENT_FAILED";

    /// <summary>Payment n'a pas répondu après le dernier essai.</summary>
    public const string PaymentTimeout = "PAYMENT_TIMEOUT";

    /// <summary>PaymentAuthorized reçu pour une commande déjà annulée : le client est débité.</summary>
    public const string PaidAfterCancellation = "PAID_AFTER_CANCELLATION";

    /// <summary>Delivery a répondu DeliveryFailed.</summary>
    public const string DeliveryFailed = "DELIVERY_FAILED";

    /// <summary>Delivery n'a pas confirmé la création de la mission après le dernier essai.</summary>
    public const string DeliveryTimeout = "DELIVERY_TIMEOUT";

    /// <summary>La livraison n'a pas été confirmée dans le délai.</summary>
    public const string DeliveryNotConfirmed = "DELIVERY_NOT_CONFIRMED";

    /// <summary>Longueur de la plus longue raison, pour dimensionner la colonne.</summary>
    public const int MaxLength = 40;
}
