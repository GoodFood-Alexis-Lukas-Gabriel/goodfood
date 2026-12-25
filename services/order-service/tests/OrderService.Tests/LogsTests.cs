using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using static OrderService.Tests.FakeCatalog;

namespace OrderService.Tests;

/// <summary>
/// Le jeton du client part vers Catalog : ni lui ni sa signature ne doivent apparaître dans
/// les logs, même au niveau Trace (où le client HTTP journalise les en-têtes) et même quand
/// Catalog répond une erreur.
/// </summary>
public class LogsTests : IDisposable
{
    private readonly OrderApiFactory _factory = new();

    public void Dispose() => _factory.Dispose();

    [Fact]
    public async Task Logs_never_contain_the_token_forwarded_to_the_catalog()
    {
        var logs = new CollectingLoggerProvider();
        using var app = _factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging =>
        {
            logging.SetMinimumLevel(LogLevel.Trace);
            logging.AddProvider(logs);
        }));
        var token = OrderApiFactoryBase.CreateToken(OrderApiFactoryBase.Alice, ["CUSTOMER"]);
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);
        var cart = new { restaurantId = Lille, items = new[] { new { menuItemId = LilleBurger, quantity = 1 } }, deliveryAddress = TestDelivery.CustomerAddressJson };

        Assert.Equal(HttpStatusCode.Created, (await client.PostAsJsonAsync("/orders", cart)).StatusCode);
        _factory.Catalog.Failure = HttpStatusCode.InternalServerError;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.PostAsJsonAsync("/orders", cart)).StatusCode);
        _factory.Catalog.Failure = 0;
        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.PostAsJsonAsync("/orders", cart)).StatusCode);

        Assert.Contains(logs.Messages, m => m.Contains("catalog.test"));
        var signature = token.Split('.')[2];
        Assert.DoesNotContain(logs.Messages, m => m.Contains(token) || m.Contains(signature));
    }

    private sealed class CollectingLoggerProvider : ILoggerProvider
    {
        private readonly ConcurrentQueue<string> _messages = new();

        public IReadOnlyCollection<string> Messages => _messages;

        public ILogger CreateLogger(string categoryName) => new CollectingLogger(_messages);

        public void Dispose()
        {
        }

        private sealed class CollectingLogger(ConcurrentQueue<string> messages) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter) =>
                messages.Enqueue($"{formatter(state, exception)} {exception}");
        }
    }
}
