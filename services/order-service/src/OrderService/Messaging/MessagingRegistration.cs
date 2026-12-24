namespace OrderService.Messaging;

public static class MessagingRegistration
{
    /// <summary>
    /// Outbox, publieur et consommateur RabbitMQ. Avec RabbitMq__Enabled=false, les messages
    /// sont écrits dans l'outbox mais ni publiés ni consommés.
    /// </summary>
    public static IServiceCollection AddOrderMessaging(this IServiceCollection services, IConfiguration configuration)
    {
        var options = configuration.GetSection(RabbitMqOptions.Section).Get<RabbitMqOptions>() ?? new RabbitMqOptions();
        services.AddSingleton(options);
        services.AddScoped<IOrderCommandHandler, OrderCommandHandler>();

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
        services.AddHostedService<OrderCommandConsumer>();
        return services;
    }
}
