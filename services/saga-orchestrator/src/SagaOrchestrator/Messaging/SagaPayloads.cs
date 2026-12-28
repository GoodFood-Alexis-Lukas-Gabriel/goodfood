using SagaOrchestrator.Domain;

namespace SagaOrchestrator.Messaging;

// Contenu (payload) des messages, champ par champ comme dans apis/events/. Un champ absent du
// JSON reçu vaut null ou Guid.Empty : le traitement le refuse (DLQ) plutôt que de deviner.

/// <summary>apis/events/order-placed.v1.schema.json. Les lignes (items) ne servent pas à la Saga.</summary>
public record OrderPlacedPayload(
    string? CustomerId,
    Guid RestaurantId,
    string? RestaurantName,
    PostalAddress? PickupAddress,
    PostalAddress? DeliveryAddress,
    decimal TotalAmount,
    string? Currency);

public record PaymentAuthorizedPayload(Guid PaymentId);

public record PaymentFailedPayload(Guid PaymentId, string? Failure, string? Reason);

public record DeliveryCreatedPayload(Guid DeliveryId);

public record DeliveryFailedPayload(string? Reason);

public record DeliveryCompletedPayload(Guid DeliveryId, string? CourierId);

public record InitiatePaymentPayload(decimal Amount, string Currency);

public record CreateDeliveryPayload(string CustomerId, Guid RestaurantId, string RestaurantName, PostalAddress PickupAddress, PostalAddress DeliveryAddress);

public record CancelOrderPayload(string Reason);

/// <summary>CompleteOrder n'a pas de contenu : un objet vide.</summary>
public record CompleteOrderPayload;
