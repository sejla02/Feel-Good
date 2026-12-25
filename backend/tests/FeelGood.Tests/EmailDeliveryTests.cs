using System.Threading.Channels;
using FeelGood.Infrastructure;
using FeelGood.Shared;
using FeelGood.Worker;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMQ.Client;

namespace FeelGood.Tests;

/// <summary>Uses a real RabbitMQ and the real worker; only the mail server is replaced.</summary>
public sealed class EmailDeliveryTests : IAsyncLifetime
{
    private sealed class Sender : IEmailSender
    {
        public Channel<EmailMessage> Attempts { get; } = Channel.CreateUnbounded<EmailMessage>();
        public int Failures { get; set; }

        public Task Send(EmailMessage message, CancellationToken ct)
        {
            Attempts.Writer.TryWrite(message);
            return Failures-- > 0 ? throw new IOException("The mail server is not available.") : Task.CompletedTask;
        }
    }

    private readonly string url = Environment.GetEnvironmentVariable("TEST_RABBITMQ_URL")
        ?? throw new InvalidOperationException("Set TEST_RABBITMQ_URL. See the tests section of README.md.");
    private readonly EmailQueue queue = new($"test.{Guid.NewGuid():N}", TimeSpan.FromMilliseconds(200));
    private readonly Sender sender = new();
    private readonly CancellationTokenSource timeout = new(TimeSpan.FromSeconds(30));
    private EmailWorker worker = null!;

    public async Task InitializeAsync()
    {
        worker = new EmailWorker(url, queue, sender, NullLogger<EmailWorker>.Instance);
        await worker.StartAsync(CancellationToken.None);
    }

    public async Task DisposeAsync()
    {
        await worker.StopAsync(CancellationToken.None);
        worker.Dispose();
        await using var connection = await new ConnectionFactory { Uri = new Uri(url) }.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        foreach (var name in Enumerable.Range(1, EmailQueue.MaxAttempts - 1).Select(queue.Retry).Append(queue.Name).Append(queue.Failed)) await channel.QueueDeleteAsync(name);
    }

    private static EmailMessage Email(string id, DateTime? expires = null) => new(id, "član@example.com", "Naslov č", "Tekst š", expires);

    private async Task Publish(params EmailMessage[] messages)
    {
        await using var bus = new RabbitEmailBus(url, queue);
        foreach (var message in messages) await bus.Publish(message, timeout.Token);
    }

    private async Task<uint> Waiting(string name)
    {
        await using var connection = await new ConnectionFactory { Uri = new Uri(url) }.CreateConnectionAsync();
        await using var channel = await connection.CreateChannelAsync();
        return await channel.MessageCountAsync(name);
    }

    [Fact]
    public async Task Email_is_retried_until_it_is_sent_and_expired_ones_are_skipped()
    {
        sender.Failures = 2;
        var email = Email("a");
        await Publish(email);
        for (var i = 0; i < 3; i++) Assert.Equal(email, await sender.Attempts.Reader.ReadAsync(timeout.Token));

        await Publish(Email("old", DateTime.UtcNow.AddMinutes(-1)), Email("b", DateTime.UtcNow.AddMinutes(1)));
        Assert.Equal("b", (await sender.Attempts.Reader.ReadAsync(timeout.Token)).Id);
        Assert.Equal(0u, await Waiting(queue.Failed));
    }

    [Fact]
    public async Task Email_that_keeps_failing_is_set_aside()
    {
        sender.Failures = EmailQueue.MaxAttempts;
        await Publish(Email("x"));
        for (var i = 0; i < EmailQueue.MaxAttempts; i++) await sender.Attempts.Reader.ReadAsync(timeout.Token);
        while (await Waiting(queue.Failed) == 0) await Task.Delay(100, timeout.Token);

        await Publish(Email("next"));
        Assert.Equal("next", (await sender.Attempts.Reader.ReadAsync(timeout.Token)).Id);
        Assert.Equal(1u, await Waiting(queue.Failed));
    }
}
