using System.Collections.Concurrent;
using System.Net;
using CatalogService.Observability;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace CatalogService.Tests;

public class MetricsTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    [Fact]
    public async Task Metrics_are_served_in_prometheus_format_on_the_management_port()
    {
        // Une requête sur l'API, pour que la métrique de durée des requêtes HTTP ait une valeur.
        await factory.CreateClientWithRoles("CUSTOMER").GetAsync("/restaurants");

        var response = await factory.CreateManagementClient(CatalogMetrics.DefaultPort).GetAsync(CatalogMetrics.Path);
        var body = await response.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/plain", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("http_server_request_duration_seconds", body);
        Assert.Contains("http_route=\"/restaurants/\"", body);
    }

    [Fact]
    public async Task Metrics_are_not_served_on_the_api_port()
    {
        // Le port de l'API est celui que la gateway publie : /metrics ne doit pas y répondre.
        var response = await factory.CreateClient().GetAsync(CatalogMetrics.Path);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

/// <summary>Risque AUTH-4 : un jeton ne doit jamais apparaître dans les logs.</summary>
public class LogsTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    [Fact]
    public async Task Logs_of_authenticated_requests_never_contain_the_token()
    {
        var logs = new CollectingLoggerProvider();
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureLogging(logging =>
        {
            logging.SetMinimumLevel(LogLevel.Trace);
            logging.AddProvider(logs);
        }));
        var token = CatalogApiFactoryBase.CreateToken(["CUSTOMER"]);
        var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new("Bearer", token);

        await client.GetAsync("/restaurants");
        client.DefaultRequestHeaders.Authorization = new("Bearer", token + "altere");
        await client.GetAsync("/restaurants");

        Assert.NotEmpty(logs.Messages);
        // La signature est la partie secrète du jeton ; on cherche aussi le jeton entier.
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
