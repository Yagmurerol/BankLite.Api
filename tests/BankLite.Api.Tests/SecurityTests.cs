using System.Net;
using System.Net.Http.Json;
using BankLite.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace BankLite.Api.Tests;

public class SecurityTests : IClassFixture<BankApp>
{
    private readonly BankApp _app;
    public SecurityTests(BankApp app) => _app = app;

    private static string Code(byte[] secret, int offset = 0)
        => TotpService.ComputeCode(secret, DateTimeOffset.UtcNow.ToUnixTimeSeconds() / 30 + offset);

    private static byte[] FromBase32(string s)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bits = string.Concat(s.Select(c => Convert.ToString(alphabet.IndexOf(c), 2).PadLeft(5, '0')));
        return Enumerable.Range(0, bits.Length / 8).Select(i => Convert.ToByte(bits.Substring(i * 8, 8), 2)).ToArray();
    }

    private static async Task<byte[]> EnableTwoFactor(HttpClient client)
    {
        var setup = await BankApp.Json(await client.PostAsJsonAsync("/api/Auth/2fa/setup", new { password = BankApp.Password }));
        var secret = FromBase32(setup.GetProperty("secret").GetString()!);
        Assert.Equal(HttpStatusCode.NoContent, (await client.PostAsJsonAsync("/api/Auth/2fa/enable", new { code = Code(secret) })).StatusCode);
        return secret;
    }

    [Theory]
    [InlineData("/api/Accounts")]
    [InlineData("/api/Transfers")]
    [InlineData("/api/Alerts")]
    [InlineData("/api/Beneficiaries")]
    [InlineData("/api/TermDeposits")]
    [InlineData("/api/Auth/me")]
    public async Task Oturumsuz_erisim_reddedilir(string path)
        => Assert.Equal(HttpStatusCode.Unauthorized, (await _app.NewClient().GetAsync(path)).StatusCode);

    [Fact]
    public async Task Oturum_cerezi_korumali_ve_token_govdede_donmez()
    {
        var response = await _app.NewClient().PostAsJsonAsync("/api/Auth/register",
            new { username = "cerez_testi", password = BankApp.Password, fullName = "Test" });
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.StartsWith("__Host-", cookie);
        foreach (var flag in new[] { "httponly", "secure", "samesite=strict" }) Assert.Contains(flag, cookie, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("token", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("nosniff", response.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Contains("default-src 'none'", response.Headers.GetValues("Content-Security-Policy").Single());
    }

    [Fact]
    public async Task Baskasinin_hesabi_gorulemez_ve_kullanilamaz()
    {
        var (edibe, _) = await _app.NewUser();
        var (kemal, _) = await _app.NewUser();
        var (edibeAccount, edibeIban) = await BankApp.NewAccount(edibe, 1000);
        var (_, kemalIban) = await BankApp.NewAccount(kemal, 1000);
        var transfer = await BankApp.Initiate(edibe, edibeAccount, kemalIban, 10);

        var list = await kemal.GetStringAsync("/api/Accounts");
        Assert.DoesNotContain(edibeIban, list);
        Assert.Equal(HttpStatusCode.NotFound, (await kemal.GetAsync($"/api/Accounts/user/{edibeAccount}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await kemal.PostAsync($"/api/Accounts/{edibeAccount}/close", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await kemal.PostAsJsonAsync("/api/Transfers/initiate",
            new { fromAccountId = edibeAccount, toIban = kemalIban, amount = 5 })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await BankApp.Confirm(kemal, transfer)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await kemal.GetAsync($"/api/Transfers/{transfer}/receipt")).StatusCode);
        Assert.Equal(1000, await BankApp.Balance(edibe, edibeAccount));
    }

    [Fact]
    public async Task Bes_hatali_denemeden_sonra_dogru_sifre_de_reddedilir()
    {
        var (_, username) = await _app.NewUser();
        var client = _app.NewClient();
        for (var i = 0; i < 5; i++)
            Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/Auth/login", new { username, password = "Yanlis!Sifre28" })).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/Auth/login", new { username, password = BankApp.Password })).StatusCode);

        await _app.WithDb(db => db.Users.Where(u => u.Username == username)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.LockoutUntil, DateTime.UtcNow.AddMinutes(-1))));
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/Auth/login", new { username, password = BankApp.Password })).StatusCode);
    }

    [Fact]
    public async Task Sifre_degisince_diger_oturumlar_kapanir()
    {
        var (first, username) = await _app.NewUser();
        var second = _app.NewClient();
        (await second.PostAsJsonAsync("/api/Auth/login", new { username, password = BankApp.Password })).EnsureSuccessStatusCode();

        Assert.Equal(HttpStatusCode.BadRequest, (await first.PostAsJsonAsync("/api/Auth/change-password",
            new { oldPassword = "Yanlis!Sifre28", newPassword = "Yepyeni!Sifre58" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await first.PostAsJsonAsync("/api/Auth/change-password",
            new { oldPassword = BankApp.Password, newPassword = BankApp.Password })).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await first.PostAsJsonAsync("/api/Auth/change-password",
            new { oldPassword = BankApp.Password, newPassword = "Yepyeni!Sifre58" })).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await first.GetAsync("/api/Auth/me")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await second.GetAsync("/api/Auth/me")).StatusCode);
    }

    [Fact]
    public async Task Cikistan_sonra_kopyalanmis_cerez_calismaz()
    {
        var (_, username) = await _app.NewUser();
        var client = _app.CreateDefaultClient(new Uri("https://localhost"));
        var login = await client.PostAsJsonAsync("/api/Auth/login", new { username, password = BankApp.Password });
        var cookie = login.Headers.GetValues("Set-Cookie").Single().Split(';')[0];

        async Task<HttpStatusCode> Send(HttpMethod method, string path)
        {
            var request = new HttpRequestMessage(method, path);
            request.Headers.Add("Cookie", cookie);
            return (await client.SendAsync(request)).StatusCode;
        }

        Assert.Equal(HttpStatusCode.OK, await Send(HttpMethod.Get, "/api/Auth/me"));
        Assert.Equal(HttpStatusCode.NoContent, await Send(HttpMethod.Post, "/api/Auth/logout"));
        Assert.Equal(HttpStatusCode.Unauthorized, await Send(HttpMethod.Get, "/api/Auth/me"));
    }

    [Fact]
    public async Task Baska_siteden_gelen_istek_reddedilir()
    {
        var (client, _) = await _app.NewUser();
        var request = new HttpRequestMessage(HttpMethod.Post, "/api/Accounts")
        {
            Content = JsonContent.Create(new { name = "Sahte", currency = "TRY", initialDeposit = 0 })
        };
        request.Headers.Add("Origin", "https://kotu-site.example");
        Assert.Equal(HttpStatusCode.Forbidden, (await client.SendAsync(request)).StatusCode);
    }

    [Fact]
    public async Task Buyuk_transfer_dogrulama_kodu_ister_ve_kod_tek_kullanimliktir()
    {
        var (client, username) = await _app.NewUser();
        var (other, _) = await _app.NewUser();
        var (from, _) = await BankApp.NewAccount(client, 50000);
        var (_, iban) = await BankApp.NewAccount(other, 0);

        var blocked = await BankApp.Initiate(client, from, iban, 6000);
        Assert.Contains("2fa_setup_required", await (await BankApp.Confirm(client, blocked)).Content.ReadAsStringAsync());

        var secret = await EnableTwoFactor(client);
        Assert.Contains("otp_required", await (await BankApp.Confirm(client, blocked)).Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.BadRequest, (await BankApp.Confirm(client, blocked, Code(secret))).StatusCode); // etkinleştirirken kullanıldı
        Assert.Equal(50000, await BankApp.Balance(client, from));

        var next = Code(secret, 1);
        Assert.Equal(HttpStatusCode.OK, (await BankApp.Confirm(client, blocked, next)).StatusCode);
        Assert.Equal(44000, await BankApp.Balance(client, from));

        var again = await BankApp.Initiate(client, from, iban, 6000);
        Assert.Equal(HttpStatusCode.BadRequest, (await BankApp.Confirm(client, again, next)).StatusCode);

        var login = await _app.NewClient().PostAsJsonAsync("/api/Auth/login", new { username, password = BankApp.Password });
        Assert.Equal(HttpStatusCode.Unauthorized, login.StatusCode);
        Assert.Contains("otp_required", await login.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Bes_hatali_koddan_sonra_transfer_iptal_olur()
    {
        var (client, _) = await _app.NewUser();
        var (other, _) = await _app.NewUser();
        var (from, _) = await BankApp.NewAccount(client, 50000);
        var (_, iban) = await BankApp.NewAccount(other, 0);
        var secret = await EnableTwoFactor(client);
        var transfer = await BankApp.Initiate(client, from, iban, 6000);

        var valid = Enumerable.Range(-2, 5).Select(i => Code(secret, i)).ToHashSet();
        var wrong = new[] { "000000", "000001", "000002", "000003", "000004", "000005", "000006" }.First(c => !valid.Contains(c));
        for (var i = 0; i < 5; i++) await BankApp.Confirm(client, transfer, wrong);

        Assert.Equal(HttpStatusCode.BadRequest, (await BankApp.Confirm(client, transfer, Code(secret, 1))).StatusCode);
        Assert.Equal(50000, await BankApp.Balance(client, from));
    }

    [Fact]
    public async Task Kucuk_transferlere_bolerek_kod_istegi_atlatilamaz()
    {
        var (client, _) = await _app.NewUser();
        var (other, _) = await _app.NewUser();
        var (from, _) = await BankApp.NewAccount(client, 50000);
        var (_, iban) = await BankApp.NewAccount(other, 0);

        var first = await BankApp.Initiate(client, from, iban, 3000);
        var second = await BankApp.Initiate(client, from, iban, 3000);
        Assert.Equal(HttpStatusCode.OK, (await BankApp.Confirm(client, first)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await BankApp.Confirm(client, second)).StatusCode);
        Assert.Equal(47000, await BankApp.Balance(client, from));
    }
}
