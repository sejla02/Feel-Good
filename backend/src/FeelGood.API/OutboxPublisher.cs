using FeelGood.Application;
using FeelGood.Domain;
using FeelGood.Infrastructure;
using FeelGood.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace FeelGood.API;

/// <summary>
/// Hands saved emails over to RabbitMQ. A message stays in the database until RabbitMQ confirms it,
/// so nothing is lost while RabbitMQ is unavailable; in rare cases an email can be sent twice.
/// </summary>
public sealed class OutboxPublisher(IServiceScopeFactory scopes, IEmailBus bus, ILogger<OutboxPublisher> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!bus.Enabled)
        {
            log.LogWarning("RABBITMQ_URL is not set, so emails are not sent.");
            return;
        }
        while (!ct.IsCancellationRequested)
        {
            var wait = TimeSpan.FromSeconds(1);
            try
            {
                while (await PublishNext(ct)) { }
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                log.LogWarning(ex, "Emails could not be handed over to RabbitMQ. Trying again.");
                wait = TimeSpan.FromSeconds(10);
            }
            try { await Task.Delay(wait, ct); }
            catch (OperationCanceledException) { return; }
        }
    }

    private async Task<bool> PublishNext(CancellationToken ct)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<FeelGoodDb>();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // The lock lets several API instances share the work.
        var message = (await db.OutboxMessages.FromSql($"""
            SELECT * FROM "OutboxMessages" WHERE "PublishedAt" IS NULL ORDER BY "Id" LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(ct)).SingleOrDefault();
        if (message is null) return false;

        var account = await db.Accounts.AsNoTracking().SingleAsync(x => x.Id == message.AccountId, ct);
        if (account is { Active: true, DeletedAt: null })
        {
            var email = message.Kind == OutboxKind.PasswordReset
                ? await ResetEmail(db, scope.ServiceProvider.GetRequiredService<IPasswordHasher<Account>>(), message, account, ct)
                : new EmailMessage(Key(message), account.Email, "Feel Good – lozinka je promijenjena", $"""
                    Zdravo {account.FirstName},

                    lozinka vašeg Feel Good računa je upravo promijenjena.
                    Ako to niste bili vi, u aplikaciji odmah odaberite „Zaboravljena lozinka?“ i postavite novu.
                    """, null);
            if (email is not null) await bus.Publish(email, ct);
        }
        message.PublishedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private static string Key(OutboxMessage message) => $"outbox-{message.Id}";

    /// <summary>Creates the code here, so its plain text is never written to the database.</summary>
    private static async Task<EmailMessage?> ResetEmail(FeelGoodDb db, IPasswordHasher<Account> hasher, OutboxMessage message,
        Account account, CancellationToken ct)
    {
        var reset = await db.PasswordResets.SingleAsync(x => x.Id == message.PasswordResetId, ct);
        if (reset.ExpiresAt <= DateTime.UtcNow) return null;
        var code = PasswordResets.NewCode();
        reset.CodeHash = hasher.HashPassword(account, code);
        return new(Key(message), account.Email, "Feel Good – kod za novu lozinku", $"""
            Zdravo {account.FirstName},

            vaš kod za novu lozinku je: {code[..4]}-{code[4..]}

            Unesite ga u aplikaciji Feel Good. Kod vrijedi {PasswordResets.Validity.TotalMinutes:0} minuta i može se iskoristiti jednom.
            Ako niste tražili novu lozinku, zanemarite ovu poruku.
            """, reset.ExpiresAt);
    }
}
