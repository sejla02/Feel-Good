using FeelGood.Shared;
using FeelGood.Worker;

var builder = Host.CreateApplicationBuilder(args);
string? Optional(string name) => builder.Configuration[name] is { Length: > 0 } value ? value : null;
string Require(string name) => Optional(name) ?? throw new InvalidOperationException($"Set the {name} environment variable.");

var url = Require("RABBITMQ_URL");
builder.Services.AddSingleton<IEmailSender>(new SmtpEmailSender(new(Require("SMTP_HOST"), int.Parse(Optional("SMTP_PORT") ?? "587"),
    Require("SMTP_FROM"), Optional("SMTP_USERNAME"), Optional("SMTP_PASSWORD"))));
builder.Services.AddHostedService(services => new EmailWorker(url, EmailQueue.Default,
    services.GetRequiredService<IEmailSender>(), services.GetRequiredService<ILogger<EmailWorker>>()));

var host = builder.Build();
host.Run();
