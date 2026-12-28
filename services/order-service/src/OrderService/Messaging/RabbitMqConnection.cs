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
/// Connexion unique au broker, ouverte à la première demande. Après une coupure, le premier qui
/// la redemande (consommateur ou publieur) en ouvre une autre, que les suivants reprennent.
/// C'est la seule reconnexion : celle du client est coupée, car les deux se gênaient, et
/// l'écoute ne revenait pas (GF-115).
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

            // Une connexion fermée n'est pas jetée : elle annonce encore la coupure à ses canaux, l'un après
            // l'autre. La jeter arrêterait cette annonce, et une file resterait sans écoute, ou un envoi en
            // attente, pour toujours. Elle ferme seule sa socket ensuite.
            var factory = new ConnectionFactory
            {
                Uri = new Uri(options.Uri ?? throw new InvalidOperationException("RabbitMq__Uri absent (voir env.example).")),
                AutomaticRecoveryEnabled = false, // Activée par défaut dans le client.
                // 30 s par défaut : un essai parti vers l'ancienne adresse d'un pod RabbitMQ recréé
                // retenait la reprise de tout le service pendant ce temps.
                RequestedConnectionTimeout = TimeSpan.FromSeconds(5),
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
