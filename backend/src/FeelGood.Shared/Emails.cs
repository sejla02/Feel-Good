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
/// The RabbitMQ queues for emails. After a failure a message waits in a retry queue and then returns to the main one.
/// Each attempt has its own retry queue, which waits twice as long as the one before.
/// </summary>
public sealed record EmailQueue(string Name, TimeSpan FirstDelay)
{
    public const int MaxAttempts = 5;
    private const string AttemptsHeader = "attempts";

    public static readonly EmailQueue Default = new("feelgood.emails", TimeSpan.FromSeconds(10));

    /// <param name="attempt">The failed attempt, counted from 1.</param>
    public string Retry(int attempt) => $"{Name}.retry.{attempt}";
    private TimeSpan Delay(int attempt) => FirstDelay * Math.Pow(2, attempt - 1);
    /// <summary>Messages that could not be sent, kept for a week for inspection.</summary>
    public string Failed => Name + ".failed";

    public async Task Declare(IChannel channel, CancellationToken ct)
    {
        await Declare(channel, Name, [], ct);
        for (var attempt = 1; attempt < MaxAttempts; attempt++)
            await Declare(channel, Retry(attempt), new()
            {
                ["x-dead-letter-exchange"] = "", ["x-dead-letter-routing-key"] = Name, ["x-message-ttl"] = (long)Delay(attempt).TotalMilliseconds
            }, ct);
        await Declare(channel, Failed, new() { ["x-message-ttl"] = (long)TimeSpan.FromDays(7).TotalMilliseconds }, ct);
    }

    private static Task Declare(IChannel channel, string name, Dictionary<string, object?> arguments, CancellationToken ct) =>
        channel.QueueDeclareAsync(name, durable: true, exclusive: false, autoDelete: false, arguments, cancellationToken: ct);

    /// <summary>Returns only after RabbitMQ confirmed that it stored the message.</summary>
    public static async Task Publish(IChannel channel, string queue, string id, ReadOnlyMemory<byte> body, CancellationToken ct,
        int attempts = 0) =>
        await channel.BasicPublishAsync("", queue, mandatory: true,
            new BasicProperties { Persistent = true, ContentType = "application/json", MessageId = id,
                Headers = new Dictionary<string, object?> { [AttemptsHeader] = attempts } }, body, ct);

    /// <returns>How often sending has already failed.</returns>
    public static int Attempts(IReadOnlyBasicProperties message) =>
        message.Headers?.TryGetValue(AttemptsHeader, out var value) == true ? Convert.ToInt32(value) : 0;

    public static readonly CreateChannelOptions Confirmed =
        new(publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);
}
