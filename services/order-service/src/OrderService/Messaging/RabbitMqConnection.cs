using RabbitMQ.Client;

namespace OrderService.Messaging;

/// <summary>Réglages RabbitMQ (section « RabbitMq » de la configuration).</summary>
public class RabbitMqOptions
{
    public const string Section = "RabbitMq";

    /// <summary>Faux : ni publication ni consommation (tests de l'API, commande « migrate »). Les messages restent dans l'outbox.</summary>
    public bool Enabled { get; set; } = true;

    /// <summary>Adresse amqp:// du broker, avec l'utilisateur et son mot de passe : vient d'un Secret, jamais de Git (forme dans env.example).</summary>
    public string? Uri { get; set; }

    /// <summary>Délai avant un nouvel essai d'un message en échec passager.</summary>
    public int RetryDelayMilliseconds { get; set; } = 5000;

    /// <summary>Nombre de nouveaux essais avant la DLQ.</summary>
    public int MaxRetries { get; set; } = 3;

    /// <summary>Intervalle entre deux lectures de l'outbox.</summary>
    public int OutboxPollMilliseconds { get; set; } = 1000;

    /// <summary>Attente avant de retenter une connexion au broker.</summary>
    public int ReconnectDelayMilliseconds { get; set; } = 5000;

    public TimeSpan RetryDelay => TimeSpan.FromMilliseconds(RetryDelayMilliseconds);
}

/// <summary>
/// Connexion unique au broker, ouverte à la première demande. Le client la rétablit seul
/// après une coupure, avec les files et les consommateurs (récupération automatique).
/// </summary>
public sealed class RabbitMqConnection(RabbitMqOptions options) : IAsyncDisposable
{
    private readonly SemaphoreSlim _lock = new(1, 1);
    private IConnection? _connection;

    public async Task<IConnection> GetAsync(CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true })
        {
            return _connection;
        }

        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (_connection is { IsOpen: true })
            {
                return _connection;
            }

            if (_connection is not null)
            {
                await _connection.DisposeAsync();
            }

            var factory = new ConnectionFactory
            {
                Uri = new Uri(options.Uri ?? throw new InvalidOperationException("RabbitMq__Uri absent (voir env.example).")),
                AutomaticRecoveryEnabled = true,
                TopologyRecoveryEnabled = true,
                ClientProvidedName = "order-service",
            };
            _connection = await factory.CreateConnectionAsync(cancellationToken);
            return _connection;
        }
        finally
        {
            _lock.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        _lock.Dispose();
    }
}
