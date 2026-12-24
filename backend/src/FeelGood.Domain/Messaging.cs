namespace FeelGood.Domain;

/// <summary>A request for a new password. Only the hash of the emailed code is stored.</summary>
public sealed class PasswordReset
{
    public int Id { get; set; }
    public required string AccountId { get; init; }
    /// <summary>Null until the email with the code is handed over for sending.</summary>
    public string? CodeHash { get; set; }
    public int Attempts { get; set; }
    public DateTime CreatedAt { get; init; }
    public DateTime ExpiresAt { get; init; }
    public DateTime? UsedAt { get; set; }
}

public enum OutboxKind { PasswordReset = 1, PasswordChanged }

/// <summary>
/// An email to send, saved together with the change that caused it. It holds no address, text or code;
/// those are filled in when it is handed over to RabbitMQ.
/// </summary>
public sealed class OutboxMessage
{
    public int Id { get; set; }
    public OutboxKind Kind { get; init; }
    public required string AccountId { get; init; }
    public int? PasswordResetId { get; init; }
    public PasswordReset? PasswordReset { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? PublishedAt { get; set; }
}
