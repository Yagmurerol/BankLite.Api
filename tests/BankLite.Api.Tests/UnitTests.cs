using System.Text;
using BankLite.Api.Services;

namespace BankLite.Api.Tests;

public class UnitTests
{
    [Fact]
    public void Uretilen_her_IBAN_gecerlidir()
    {
        var service = new IbanService();
        for (var i = 0; i < 2000; i++) Assert.True(service.IsValidTr(IbanGenerator.Generate()));
    }

    [Theory]
    [InlineData("TR330006100519786457841326", true)]  // TR IBAN biçimi için bilinen örnek
    [InlineData("TR340006100519786457841326", false)]
    [InlineData("TR33000610051978645784132", false)]
    [InlineData("TR33000610051978645784132A", false)]
    public void IBAN_kontrol_hanesi_dogrulanir(string iban, bool valid)
        => Assert.Equal(valid, new IbanService().IsValidTr(iban));

    [Theory] // RFC 6238 Ek B, SHA-1 (son 6 hane)
    [InlineData(59, "287082")]
    [InlineData(1111111109, "081804")]
    [InlineData(1234567890, "005924")]
    [InlineData(20000000000, "353130")]
    public void TOTP_standart_degerleri_uretir(long time, string expected)
        => Assert.Equal(expected, TotpService.ComputeCode(Encoding.ASCII.GetBytes("12345678901234567890"), time / 30));

    [Theory]
    [InlineData("kisa1!A")]
    [InlineData("hepsikucuk!7259")]
    [InlineData("Abcdef!7259x")]
    public void Zayif_sifre_reddedilir(string password)
        => Assert.False(PasswordValidator.Validate(password).IsValid);
}
