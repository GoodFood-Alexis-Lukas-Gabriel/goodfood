package com.goodfood.notification.messaging;

import org.springframework.amqp.rabbit.listener.RabbitListenerEndpointRegistry;
import org.springframework.boot.health.contributor.Health;
import org.springframework.boot.health.contributor.HealthIndicator;
import org.springframework.stereotype.Component;

/**
 * En échec quand le service n'écoute plus sa file. Si RabbitMQ refuse nos files, Spring arrête l'écoute pour de bon mais
 * garde la connexion : sans ce contrôle, le service aurait l'air sain et ne lirait plus rien.
 */
@Component
public class ListenerHealthIndicator implements HealthIndicator {

    private final RabbitListenerEndpointRegistry listeners;

    ListenerHealthIndicator(RabbitListenerEndpointRegistry listeners) {
        this.listeners = listeners;
    }

    @Override
    public Health health() {
        boolean listening = listeners.getListenerContainers().stream().allMatch(listener -> listener.isRunning());
        return listening ? Health.up().build() : Health.down().build();
    }
}
