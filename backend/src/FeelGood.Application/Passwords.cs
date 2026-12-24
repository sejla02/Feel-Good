using System.ComponentModel.DataAnnotations;
using FeelGood.Shared;

namespace FeelGood.Application;

/// <param name="Login">Username or email.</param>
public sealed record ForgotPasswordInput([Required, StringLength(254)] string Login);
public sealed record ResetPasswordInput([Required, StringLength(254)] string Login, [Required, StringLength(20)] string Code,
    [Required, StringLength(128, MinimumLength = 12)] string NewPassword);
public sealed record ChangePasswordInput([Required, StringLength(128)] string CurrentPassword,
    [Required, StringLength(128, MinimumLength = 12)] string NewPassword);

/// <summary>Hands emails over for sending.</summary>
public interface IEmailBus
{
    bool Enabled { get; }
    /// <summary>Returns only after the message is safely stored; otherwise throws.</summary>
    Task Publish(EmailMessage message, CancellationToken ct);
}
