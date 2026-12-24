using System.Text;
using System.Text.Json;
using FeelGood.Shared;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace FeelGood.Worker;

/// <summary>Takes emails from RabbitMQ and sends them. A failed one is tried again later, up to a limit.</summary>
public sealed class EmailWorker(string url, EmailQueue queue, IEmailSender sender, ILogger<EmailWorker> log) : BackgroundService
{
    public const int MaxAttempts = 5;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try { await Consume(ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex) { log.LogWarning(ex, "The connection to RabbitMQ failed. Trying again."); }
            try { await Task.Delay(TimeSpan.FromSeconds(5), ct); }
            catch (OperationCanceledException) { return; }
        }
    }

    /// <summary>Runs until the channel closes.</summary>
    private async Task Consume(CancellationToken ct)
    {
        await using var connection = await new ConnectionFactory { Uri = new Uri(url), AutomaticRecoveryEnabled = false }.CreateConnectionAsync(ct);
        await using var channel = await connection.CreateChannelAsync(EmailQueue.Confirmed, ct);
        await queue.Declare(channel, ct);
        await channel.BasicQosAsync(0, 1, false, ct);

        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.ChannelShutdownAsync += (_, _) => { closed.TrySetResult(); return Task.CompletedTask; };
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += async (_, delivery) =>
        {
            try { await Handle(channel, delivery, ct); }
            catch (Exception ex)
            {
                // Unacknowledged messages return to the queue after reconnecting.
                if (!ct.IsCancellationRequested) log.LogError(ex, "A message could not be settled.");
                closed.TrySetResult();
            }
        };
        await channel.BasicConsumeAsync(queue.Name, autoAck: false, consumer, ct);
        log.LogInformation("Waiting for emails.");
        await closed.Task.WaitAsync(ct);
    }

    private async Task Handle(IChannel channel, BasicDeliverEventArgs delivery, CancellationToken ct)
    {
        // Logs name only the message id; the content may hold a password code.
        var id = delivery.BasicProperties.MessageId ?? "?";
        EmailMessage message;
        try { message = EmailMessage.Parse(delivery.Body.Span); }
        catch (JsonException)
        {
            log.LogError("Message {Id} is not a valid email.", id);
            await Fail(channel, delivery, id, ct);
            return;
        }

        if (message.ExpiresAt <= DateTime.UtcNow) log.LogInformation("Email {Id} has expired and is not sent.", id);
        else
        {
            try { await sender.Send(message, ct); }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                var attempt = Rejections(delivery) + 1;
                log.LogWarning("Email {Id} was not sent, attempt {Attempt} of {Max}: {Error}", id, attempt, MaxAttempts, ex.GetType().Name);
                if (attempt >= MaxAttempts) await Fail(channel, delivery, id, ct);
                else await channel.BasicNackAsync(delivery.DeliveryTag, false, requeue: false, ct);
                return;
            }
            log.LogInformation("Email {Id} was sent.", id);
        }
        await channel.BasicAckAsync(delivery.DeliveryTag, false, ct);
    }

    private async Task Fail(IChannel channel, BasicDeliverEventArgs delivery, string id, CancellationToken ct)
    {
        await EmailQueue.Publish(channel, queue.Failed, id, delivery.Body, ct);
        await channel.BasicAckAsync(delivery.DeliveryTag, false, ct);
    }

    /// <summary>RabbitMQ counts in the "x-death" header how often this queue rejected the message.</summary>
    private int Rejections(BasicDeliverEventArgs delivery)
    {
        if (delivery.BasicProperties.Headers?.TryGetValue("x-death", out var value) != true || value is not IEnumerable<object> deaths) return 0;
        static string? Text(object? value) => value is byte[] bytes ? Encoding.UTF8.GetString(bytes) : value as string;
        return deaths.OfType<IDictionary<string, object?>>()
            .Where(x => Text(x["queue"]) == queue.Name && Text(x["reason"]) == "rejected").Sum(x => Convert.ToInt32(x["count"]));
    }
}
