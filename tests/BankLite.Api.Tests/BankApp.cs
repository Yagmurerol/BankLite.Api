using System.Net.Http.Json;
using System.Text.Json;
using BankLite.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace BankLite.Api.Tests;

/// <summary>Uygulamayı gerçek SQL Server üzerinde, her koşuda yeni bir veritabanıyla başlatır.</summary>
public class BankApp : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Password = "Guclu!Sifre2947";
    private readonly string _database = "BankLiteTest_" + Guid.NewGuid().ToString("N");

    protected virtual IEnumerable<(string, string)> Settings => Array.Empty<(string, string)>();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        var server = Environment.GetEnvironmentVariable("BANKLITE_TEST_SQL")
                     ?? "Server=.;Trusted_Connection=True;TrustServerCertificate=True";
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Default", $"{server};Database={_database}");
        builder.UseSetting("Jwt:Key", Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N"));
        builder.UseSetting("AllowedHosts", "*");
        builder.UseSetting("Demo:AllowInitialDeposit", "true");
        builder.UseSetting("Security:BCryptWorkFactor", "4");
        builder.UseSetting("RateLimits:AuthPerMinute", "10000");
        builder.UseSetting("RateLimits:MoneyPerMinute", "10000");
        builder.UseSetting("RateLimits:GeneralPerMinute", "100000");
        foreach (var (key, value) in Settings) builder.UseSetting(key, value);
    }

    public async Task InitializeAsync() => await WithDb(db => db.Database.MigrateAsync());

    async Task IAsyncLifetime.DisposeAsync()
    {
        await WithDb(db => db.Database.EnsureDeletedAsync());
        await DisposeAsync();
    }

    public async Task WithDb(Func<BankLiteDbContext, Task> action)
    {
        using var scope = Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<BankLiteDbContext>());
    }

    public HttpClient NewClient() => CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false
    });

    public async Task<(HttpClient Client, string Username)> NewUser()
    {
        var client = NewClient();
        var username = "u" + Guid.NewGuid().ToString("N")[..12];
        var response = await client.PostAsJsonAsync("/api/Auth/register", new { username, password = Password, fullName = "Test Kullanıcı" });
        response.EnsureSuccessStatusCode();
        return (client, username);
    }

    public static async Task<(int Id, string Iban)> NewAccount(HttpClient client, decimal balance, string currency = "TRY")
    {
        var response = await client.PostAsJsonAsync("/api/Accounts", new { name = "Vadesiz", currency, initialDeposit = balance });
        var json = await Json(response);
        return (json.GetProperty("id").GetInt32(), json.GetProperty("iban").GetString()!);
    }

    public static async Task<decimal> Balance(HttpClient client, int accountId)
        => (await client.GetFromJsonAsync<JsonElement>("/api/Accounts")).EnumerateArray()
            .Single(a => a.GetProperty("id").GetInt32() == accountId).GetProperty("balance").GetDecimal();

    public static async Task<JsonElement> Json(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}: {text}");
        return JsonDocument.Parse(text).RootElement;
    }

    public static async Task<int> Initiate(HttpClient client, int from, string iban, decimal amount, string? key = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/Transfers/initiate")
        {
            Content = JsonContent.Create(new { fromAccountId = from, toIban = iban, amount })
        };
        if (key is not null) request.Headers.Add("X-Idempotency-Key", key);
        return (await Json(await client.SendAsync(request))).GetProperty("transferId").GetInt32();
    }

    public static Task<HttpResponseMessage> Confirm(HttpClient client, int id, string? otpCode = null)
        => client.PostAsJsonAsync($"/api/Transfers/{id}/confirm", new { otpCode });
}
