using FeelGood.API;
using FeelGood.Domain;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using System.Text;
using FeelGood.Application;
using FeelGood.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);
string Require(string name) => builder.Configuration[name] is { Length: > 0 } value
    ? value : throw new InvalidOperationException($"Set the {name} environment variable.");
var keyBytes = Encoding.UTF8.GetBytes(Require("JWT_KEY"));
if (keyBytes.Length < 32) throw new InvalidOperationException("JWT_KEY must be at least 32 bytes.");
var key = new SymmetricSecurityKey(keyBytes);
const string issuer = AccountSessions.Issuer;

builder.Services.AddControllers(options =>
    options.ModelMetadataDetailsProviders.Add(new BosnianValidation()));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<LoginLimiter>();
builder.Services.AddScoped<AccountStore>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<ReferenceStore>();
builder.Services.AddScoped<ImageStore>();
builder.Services.AddScoped<ConsultationStore>();
builder.Services.AddScoped<NoticeStore>();
builder.Services.AddScoped<MessageStore>();
builder.Services.AddScoped<RecommendationStore>();
builder.Services.AddScoped<AdminStore>();
builder.Services.AddScoped<IPasswordHasher<Account>, PasswordHasher<Account>>();
builder.Services.AddSingleton(key);
builder.Services.AddScoped<AccountSessions>();
builder.Services.AddScoped<PasswordResets>();
var rabbit = builder.Configuration["RABBITMQ_URL"];
builder.Services.AddSingleton<IEmailBus>(_ => new RabbitEmailBus(rabbit));
builder.Services.AddHostedService<OutboxPublisher>();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiErrors>();
builder.Services.AddDbContext<FeelGoodDb>(options => options.UseNpgsql(Require("DATABASE_CONNECTION")));
builder.Services.AddScoped<IWorkouts, WorkoutStore>();
builder.Services.AddScoped<INutritionPlans, NutritionPlanStore>();
builder.Services.AddScoped<IProgress, ProgressStore>();
builder.Services.AddScoped<IActivity, ActivityStore>();
builder.Services.AddScoped<HomeStore>();
builder.Services.AddScoped<PaymentStore>();
builder.Services.AddScoped<IMemberships>(services => services.GetRequiredService<PaymentStore>());
builder.Services.AddHttpClient(nameof(StripeGateway), client => client.Timeout = TimeSpan.FromSeconds(6));
builder.Services.AddSingleton<IPaymentGateway>(services => new StripeGateway(
    builder.Configuration["STRIPE_SECRET_KEY"], builder.Configuration["STRIPE_WEBHOOK_SECRET"],
    services.GetRequiredService<IHttpClientFactory>().CreateClient(nameof(StripeGateway))));
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.TokenValidationParameters = new()
    {
        ValidateIssuer = true, ValidIssuer = issuer, ValidateAudience = true, ValidAudience = issuer,
        ValidateIssuerSigningKey = true, IssuerSigningKey = key, ValidateLifetime = true,
        ClockSkew = TimeSpan.Zero
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var services = context.HttpContext.RequestServices;
            var sessions = services.GetRequiredService<AccountSessions>();
            var owner = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
            var id = context.Principal?.FindFirstValue(JwtRegisteredClaimNames.Jti);
            if (!await sessions.IsActive(id, owner, context.HttpContext.RequestAborted))
                context.Fail("Session ended.");
        }
    };
});
builder.Services.AddAuthorization();

var app = builder.Build();
// Created now, so a wrong Stripe key stops the start instead of the first payment.
_ = app.Services.GetRequiredService<IPaymentGateway>();
app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapGet("/health", async (FeelGoodDb db, CancellationToken ct) =>
    await db.Database.CanConnectAsync(ct) ? Results.Ok() : Results.StatusCode(503));

await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<FeelGoodDb>();
    await db.Database.MigrateAsync();
    // Only initialise demo passwords, so a later password change survives a restart.
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<Account>>();
    foreach (var (id, variable) in new[] { ("Admin", "DEMO_ADMIN_PASSWORD"), ("Member", "DEMO_MEMBER_PASSWORD") })
    {
        var account = await db.Accounts.SingleAsync(a => a.Id == id);
        var password = Require(variable);
        if (string.IsNullOrEmpty(account.PasswordHash) && account.DeletedAt is null)
            account.PasswordHash = hasher.HashPassword(account, password);
    }
    var trainerPassword = builder.Configuration["DEMO_TRAINER_PASSWORD"];
    if (!string.IsNullOrWhiteSpace(trainerPassword))
    {
        var trainer = await db.Accounts.SingleAsync(a => a.Id == "Trainer");
        if (string.IsNullOrEmpty(trainer.PasswordHash) && trainer.DeletedAt is null)
            trainer.PasswordHash = hasher.HashPassword(trainer, trainerPassword);
    }
    await db.SaveChangesAsync();
    if (bool.TryParse(builder.Configuration["DEMO_DATA"], out var demoData) && demoData)
        await DemoData.Seed(db, account => hasher.HashPassword(account, account.Role == AccountRoles.Trainer && !string.IsNullOrWhiteSpace(trainerPassword)
            ? trainerPassword : Require("DEMO_MEMBER_PASSWORD")));
}
app.Run();

