package com.goodfood.notification.events;

import java.math.BigDecimal;
import java.util.List;

/**
 * Une commande passée (contrat : apis/events/order-placed.v1.schema.json). Le client et les deux adresses du message ne
 * sont pas lus : l'e-mail ne les montre pas.
 */
public record OrderPlaced(String restaurantName, List<Item> items, BigDecimal totalAmount) {

    public record Item(String productName, int quantity, BigDecimal unitPrice) {}

    public OrderPlaced {
        items = List.copyOf(items);
    }
}
