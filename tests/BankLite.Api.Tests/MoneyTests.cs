using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;

namespace BankLite.Api.Tests;

public class MoneyTests : IClassFixture<BankApp>
{
    private readonly BankApp _app;
    public MoneyTests(BankApp app) => _app = app;

    [Fact]
    public async Task Para_onaydan_once_hareket_etmez_ve_bir_kez_aktarilir()
    {
        var (sender, _) = await _app.NewUser();
        var (receiver, _) = await _app.NewUser();
        var (from, _) = await BankApp.NewAccount(sender, 500);
        var (to, iban) = await BankApp.NewAccount(receiver, 0);

        var id = await BankApp.Initiate(sender, from, iban, 120.50m);
        Assert.Equal(500, await BankApp.Balance(sender, from));

        // Aynı onay eşzamanlı 5 kez
        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => BankApp.Confirm(sender, id)));

        Assert.Equal(379.50m, await BankApp.Balance(sender, from));
        Assert.Equal(120.50m, await BankApp.Balance(receiver, to));
        var receipt = await BankApp.Json(await sender.GetAsync($"/api/Transfers/{id}/receipt"));
        Assert.StartsWith("RCPT-", receipt.GetProperty("receiptNo").GetString());
    }

    [Fact]
    public async Task Eszamanli_transferler_bakiyeyi_eksiye_dusuremez()
    {
        var (sender, _) = await _app.NewUser();
        var (receiver, _) = await _app.NewUser();
        var (from, _) = await BankApp.NewAccount(sender, 300);
        var (to, iban) = await BankApp.NewAccount(receiver, 0);

        var ids = new List<int>();
        for (var i = 0; i < 10; i++) ids.Add(await BankApp.Initiate(sender, from, iban, 100));
        var results = await Task.WhenAll(ids.Select(id => BankApp.Confirm(sender, id)));

        Assert.Equal(3, results.Count(r => r.StatusCode == HttpStatusCode.OK));
        Assert.Equal(0, await BankApp.Balance(sender, from));
        Assert.Equal(300, await BankApp.Balance(receiver, to));
    }

    [Fact]
    public async Task Karsilikli_eszamanli_transferlerde_toplam_para_degismez()
    {
        var (a, _) = await _app.NewUser();
        var (b, _) = await _app.NewUser();
        var (accountA, ibanA) = await BankApp.NewAccount(a, 1000);
        var (accountB, ibanB) = await BankApp.NewAccount(b, 1000);

        var confirms = new List<Task<HttpResponseMessage>>();
        var pending = new List<(HttpClient, int)>();
        for (var i = 0; i < 8; i++)
        {
            pending.Add((a, await BankApp.Initiate(a, accountA, ibanB, 10)));
            pending.Add((b, await BankApp.Initiate(b, accountB, ibanA, 7)));
        }
        foreach (var (client, id) in pending) confirms.Add(BankApp.Confirm(client, id));
        var results = await Task.WhenAll(confirms);

        Assert.All(results, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));
        Assert.Equal(1000 - 80 + 56, await BankApp.Balance(a, accountA));
        Assert.Equal(1000 + 80 - 56, await BankApp.Balance(b, accountB));
    }

    [Fact]
    public async Task Ayni_idempotency_anahtari_tek_transfer_olusturur()
    {
        var (sender, _) = await _app.NewUser();
        var (receiver, _) = await _app.NewUser();
        var (from, _) = await BankApp.NewAccount(sender, 500);
        var (_, iban) = await BankApp.NewAccount(receiver, 0);

        var ids = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => BankApp.Initiate(sender, from, iban, 50, "ayni-anahtar")));
        Assert.Single(ids.Distinct());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-50)]
    [InlineData(10.001)]
    [InlineData(501)]
    public async Task Gecersiz_tutar_reddedilir(decimal amount)
    {
        var (sender, _) = await _app.NewUser();
        var (receiver, _) = await _app.NewUser();
        var (from, _) = await BankApp.NewAccount(sender, 500);
        var (_, iban) = await BankApp.NewAccount(receiver, 0);
        var response = await sender.PostAsJsonAsync("/api/Transfers/initiate", new { fromAccountId = from, toIban = iban, amount });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Gunluk_limit_asilamaz()
    {
        var (sender, username) = await _app.NewUser();
        var (receiver, _) = await _app.NewUser();
        var (from, _) = await BankApp.NewAccount(sender, 1000);
        var (_, iban) = await BankApp.NewAccount(receiver, 0);
        var first = await BankApp.Initiate(sender, from, iban, 100);
        (await BankApp.Confirm(sender, first)).EnsureSuccessStatusCode();

        // Bugün limitin tamamı gönderilmiş gibi yap
        await _app.WithDb(db => db.Transfers.Where(t => t.Id == first).ExecuteUpdateAsync(s => s.SetProperty(t => t.Amount, 100000m)));
        var second = await BankApp.Initiate(sender, from, iban, 1);
        Assert.Equal(HttpStatusCode.BadRequest, (await BankApp.Confirm(sender, second)).StatusCode);
        Assert.Equal(900, await BankApp.Balance(sender, from));
        Assert.NotEmpty(username);
    }

    [Fact]
    public async Task Vadeli_hesapta_faizi_banka_belirler_ve_erken_bozmada_ana_para_doner()
    {
        var (client, _) = await _app.NewUser();
        var (account, _) = await BankApp.NewAccount(client, 1000);
        var opened = await BankApp.Json(await client.PostAsJsonAsync("/api/TermDeposits/open",
            new { fromAccountId = account, payoutAccountId = account, principal = 1000, days = 365, rate = 100 }));
        Assert.Equal(0.35m, opened.GetProperty("rate").GetDecimal());
        Assert.Equal(0, await BankApp.Balance(client, account));

        var id = opened.GetProperty("id").GetInt32();
        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => client.PostAsync($"/api/TermDeposits/{id}/close", null)));
        Assert.Equal(1000, await BankApp.Balance(client, account));
    }

    [Fact]
    public async Task Vadesi_dolan_hesap_faiziyle_doner()
    {
        var (client, _) = await _app.NewUser();
        var (account, _) = await BankApp.NewAccount(client, 1000);
        var id = (await BankApp.Json(await client.PostAsJsonAsync("/api/TermDeposits/open",
            new { fromAccountId = account, payoutAccountId = account, principal = 1000, days = 365 }))).GetProperty("id").GetInt32();
        await _app.WithDb(db => db.TermDeposits.Where(d => d.Id == id).ExecuteUpdateAsync(s => s
            .SetProperty(d => d.StartDate, DateTime.UtcNow.AddDays(-366)).SetProperty(d => d.MaturityDate, DateTime.UtcNow.AddDays(-1))));
        await BankApp.Json(await client.PostAsync($"/api/TermDeposits/{id}/close", null));
        Assert.Equal(1350, await BankApp.Balance(client, account));
    }
}

/// <summary>Yayın ayarlarına yakın koşul: demo bakiyesi kapalı, giriş sınırı açık.</summary>
public class StrictApp : BankApp
{
    protected override IEnumerable<(string, string)> Settings => new[]
    {
        ("Demo:AllowInitialDeposit", "false"), ("RateLimits:AuthPerMinute", "5")
    };
}

public class StrictTests : IClassFixture<StrictApp>
{
    private readonly StrictApp _app;
    public StrictTests(StrictApp app) => _app = app;

    [Fact]
    public async Task Demo_kapaliyken_para_uretilemez_ve_giris_denemeleri_sinirlanir()
    {
        var (client, _) = await _app.NewUser();
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/Accounts",
            new { name = "Bedava para", currency = "TRY", initialDeposit = 1000 })).StatusCode);

        var statuses = new List<HttpStatusCode>();
        for (var i = 0; i < 8; i++)
            statuses.Add((await _app.NewClient().PostAsJsonAsync("/api/Auth/login", new { username = "yok_boyle_biri", password = "x" })).StatusCode);
        Assert.Contains(HttpStatusCode.TooManyRequests, statuses);
    }
}
