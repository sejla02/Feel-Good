using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using FeelGood.Application;
using FeelGood.Infrastructure;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace FeelGood.Tests;

/// <summary>Runs the real API against a new PostgreSQL database that is dropped afterwards.</summary>
public sealed class ApiFixture : IAsyncLifetime
{
    public const string AdminPassword = "Test-Admin-Password-1";
    public const string MemberPassword = "Test-Member-Password-1";
    public const string TrainerPassword = "Test-Trainer-Password-1";

    /// <summary>Takes the place of Stripe in every test.</summary>
    public static FakeGateway Gateway { get; } = new();

    /// <summary>Takes the place of RabbitMQ, except in EmailDeliveryTests.</summary>
    public static FakeBus Bus { get; } = new();

    public WebApplicationFactory<Program> Api { get; private set; } = null!;

    public Task InitializeAsync()
    {
        var server = Environment.GetEnvironmentVariable("TEST_DATABASE_SERVER")
            ?? throw new InvalidOperationException("Set TEST_DATABASE_SERVER. See the tests section of README.md.");
        var connection = new NpgsqlConnectionStringBuilder(server) { Database = $"feelgood_test_{Guid.NewGuid():N}" };
        Environment.SetEnvironmentVariable("DATABASE_CONNECTION", connection.ConnectionString);
        Environment.SetEnvironmentVariable("JWT_KEY", "test-only-signing-key-0123456789-abcdef");
        Environment.SetEnvironmentVariable("DEMO_ADMIN_PASSWORD", AdminPassword);
        Environment.SetEnvironmentVariable("DEMO_MEMBER_PASSWORD", MemberPassword);
        Environment.SetEnvironmentVariable("DEMO_TRAINER_PASSWORD", TrainerPassword);
        Api = Start();
        return Task.CompletedTask;
    }

    public static WebApplicationFactory<Program> Start()
    {
        var api = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IPaymentGateway>(Gateway).AddSingleton<IEmailBus>(Bus)));
        _ = api.Server;
        return api;
    }

    public async Task DisposeAsync()
    {
        await Database(db => db.Database.EnsureDeletedAsync());
        await Api.DisposeAsync();
    }

    public async Task<T> Database<T>(Func<FeelGoodDb, Task<T>> action)
    {
        await using var scope = Api.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<FeelGoodDb>());
    }

    public Task<HttpClient> Admin() => SignIn(Api, "admin", AdminPassword);
    public Task<HttpClient> Member() => SignIn(Api, "member", MemberPassword);
    public Task<HttpClient> Trainer() => SignIn(Api, "trainer", TrainerPassword);

    public static async Task<HttpClient> SignIn(WebApplicationFactory<Program> api, string username, string password)
    {
        var client = api.CreateClient();
        var response = await client.PostAsJsonAsync("/api/auth/login", new { username, password });
        response.EnsureSuccessStatusCode();
        var session = await response.Content.ReadFromJsonAsync<JsonElement>();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", session.GetProperty("token").GetString());
        return client;
    }

    public async Task<(HttpClient Client, string Username)> NewMember(object? details = null)
    {
        var username = "u" + Guid.NewGuid().ToString("N")[..12];
        var response = await Register(username, details);
        Assert.Equal(System.Net.HttpStatusCode.Created, response.StatusCode);
        return (await SignIn(Api, username, "Lozinka-Test-123"), username);
    }

    public async Task<HttpResponseMessage> Register(string username, object? details = null)
    {
        var data = new Dictionary<string, object?>
        {
            ["username"] = username, ["email"] = username + "@example.com", ["firstName"] = "Test",
            ["lastName"] = "Član", ["password"] = "Lozinka-Test-123", ["birthDate"] = "1999-05-04"
        };
        if (details is not null)
            foreach (var property in details.GetType().GetProperties()) data[property.Name] = property.GetValue(details);
        using var client = Api.CreateClient();
        return await client.PostAsJsonAsync("/api/auth/register", data);
    }
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>;
