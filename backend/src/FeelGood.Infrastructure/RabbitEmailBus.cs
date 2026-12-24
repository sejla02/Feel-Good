using FeelGood.Application;
using FeelGood.Shared;
using RabbitMQ.Client;

namespace FeelGood.Infrastructure;

/// <summary>Publishes emails to RabbitMQ. Meant for one caller at a time; reconnects after a failure.</summary>
public sealed class RabbitEmailBus(string? url, EmailQueue? queue = null) : IEmailBus, IAsyncDisposable
{
    private readonly EmailQueue queue = queue ?? EmailQueue.Default;
    private IConnection? connection;
    private IChannel? channel;

    public bool Enabled => !string.IsNullOrWhiteSpace(url);

    public async Task Publish(EmailMessage message, CancellationToken ct)
    {
        try
        {
            if (channel is not { IsOpen: true })
            {
                await DisposeAsync();
                connection = await new ConnectionFactory { Uri = new Uri(url!), AutomaticRecoveryEnabled = false }.CreateConnectionAsync(ct);
                channel = await connection.CreateChannelAsync(EmailQueue.Confirmed, ct);
                await queue.Declare(channel, ct);
            }
            await EmailQueue.Publish(channel, queue.Name, message.Id, message.Serialize(), ct);
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        var (oldChannel, oldConnection) = (channel, connection);
        (channel, connection) = (null, null);
        if (oldChannel is not null) await oldChannel.DisposeAsync();
        if (oldConnection is not null) await oldConnection.DisposeAsync();
    }
}
