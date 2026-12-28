package com.goodfood.notification.events;

/**
 * Une commande annulée (contrat : apis/events/order-cancelled.v1.schema.json). Le client du message n'est pas lu :
 * l'e-mail ne le montre pas.
 */
public record OrderCancelled(String reason) {}
