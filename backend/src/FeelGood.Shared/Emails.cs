using System.Text.Json;
using RabbitMQ.Client;

namespace FeelGood.Shared;

/// <param name="Id">Stays the same when a message is delivered twice.</param>
/// <param name="ExpiresAt">After this the email is of no use and is not sent.</param>
public sealed record EmailMessage(string Id, string To, string Subject, string Body, DateTime? ExpiresAt)
{
    public byte[] Serialize() => JsonSerializer.SerializeToUtf8Bytes(this);
    public static EmailMessage Parse(ReadOnlySpan<byte> json) =>
        JsonSerializer.Deserialize<EmailMessage>(json) ?? throw new JsonException("Empty message.");
}

/// <summary>
/// The RabbitMQ queues for emails. A rejected message waits in the retry queue and then returns to the main one.
/// </summary>
public sealed record EmailQueue(string Name, TimeSpan RetryDelay)
{
    public static readonly EmailQueue Default = new("feelgood.email", TimeSpan.FromSeconds(30));

    public string Retry => Name + ".retry";
    /// <summary>Messages that could not be sent, kept for a week for inspection.</summary>
    public string Failed => Name + ".failed";

    public async Task Declare(IChannel channel, CancellationToken ct)
    {
        await Declare(channel, Name, new() { ["x-dead-letter-exchange"] = "", ["x-dead-letter-routing-key"] = Retry }, ct);
        await Declare(channel, Retry, new()
        {
            ["x-dead-letter-exchange"] = "", ["x-dead-letter-routing-key"] = Name, ["x-message-ttl"] = (long)RetryDelay.TotalMilliseconds
        }, ct);
        await Declare(channel, Failed, new() { ["x-message-ttl"] = (long)TimeSpan.FromDays(7).TotalMilliseconds }, ct);
    }

    private static Task Declare(IChannel channel, string name, Dictionary<string, object?> arguments, CancellationToken ct) =>
        channel.QueueDeclareAsync(name, durable: true, exclusive: false, autoDelete: false, arguments, cancellationToken: ct);

    /// <summary>Returns only after RabbitMQ confirmed that it stored the message.</summary>
    public static async Task Publish(IChannel channel, string queue, string id, ReadOnlyMemory<byte> body, CancellationToken ct) =>
        await channel.BasicPublishAsync("", queue, mandatory: true,
            new BasicProperties { Persistent = true, ContentType = "application/json", MessageId = id }, body, ct);

    public static readonly CreateChannelOptions Confirmed =
        new(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);
}
