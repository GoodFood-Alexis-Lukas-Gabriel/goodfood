using OrderService.Domain;

namespace OrderService.Tests;

/// <summary>
/// Restaurant et adresses de démonstration, les mêmes que l'exemple de OrderPlaced
/// (apis/events/examples/order-placed.v1.json) et que le restaurant de Lille du catalogue.
/// </summary>
public static class TestDelivery
{
    public static PostalAddress LillePickup => new("12 rue Faidherbe", PostalCode: null, "Lille", Country: null);

    public static PostalAddress CustomerAddress => new("8 place du Théâtre", "59800", "Lille", "FR", "3e étage, digicode à l'interphone");

    public static OrderDelivery Lille => new("GoodFood Lille Centre", LillePickup, CustomerAddress);

    public static OrderDelivery To(PostalAddress? deliveryAddress) => Lille with { DeliveryAddress = deliveryAddress };

    /// <summary><see cref="CustomerAddress"/> telle que l'application web l'envoie dans POST /orders.</summary>
    public static readonly object CustomerAddressJson = new
    {
        street = "8 place du Théâtre",
        postalCode = "59800",
        city = "Lille",
        country = "FR",
        instructions = "3e étage, digicode à l'interphone",
    };
}
