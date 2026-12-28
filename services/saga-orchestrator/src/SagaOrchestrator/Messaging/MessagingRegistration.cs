namespace SagaOrchestrator.Messaging;

public static class MessagingRegistration
{
    /// <summary>
    /// Traitement des événements, relevé des délais, outbox et consommateur RabbitMQ. Avec
    /// RabbitMq__Enabled=false, les délais sont relevés et les commandes écrites dans l'outbox,
    /// mais rien n'est publié ni consommé.
    /// </summary>
    public static IServiceCollection AddSagaMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(RabbitMqOptions.Section).Get<RabbitMqOptions>() ?? new RabbitMqOptions();
        services.AddSingleton(options);
        services.AddScoped<ISagaEventHandler, SagaEventHandler>();
        services.AddHostedService<DeadlineWatcher>();

        if (!options.Enabled)
        {
            return services;
        }

        if (string.IsNullOrWhiteSpace(options.Uri))
        {
            throw new InvalidOperationException(
                "Adresse du broker absente : définir RabbitMq__Uri (adresse amqp:// avec l'utilisateur et son mot de passe, " +
                "voir env.example), ou RabbitMq__Enabled=false pour démarrer sans RabbitMQ.");
        }

        services.AddSingleton<RabbitMqConnection>();
        services.AddSingleton<OutboxPublisher>();
        services.AddHostedService(provider => provider.GetRequiredService<OutboxPublisher>());
        services.AddHostedService<SagaEventConsumer>();
        return services;
    }
}
