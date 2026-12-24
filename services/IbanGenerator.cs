using System.Security.Cryptography;

namespace BankLite.Api.Services
{
    public static class IbanGenerator
    {
        // Demo banka kodu. Gerçek bir bankaya ait değildir.
        private const string BankCode = "99999";

        /// <summary>TR + 2 kontrol hanesi + 5 banka kodu + 1 rezerv + 16 hesap numarası.</summary>
        public static string Generate()
        {
            var account = new char[16];
            for (var i = 0; i < account.Length; i++)
                account[i] = (char)('0' + RandomNumberGenerator.GetInt32(10));

            var bban = BankCode + "0" + new string(account);

            // ISO 13616: "TR00" sona taşınır (T=29, R=27), kontrol hanesi 98 - (sayı mod 97)
            var mod = 0;
            foreach (var digit in bban + "292700")
                mod = (mod * 10 + (digit - '0')) % 97;

            return $"TR{98 - mod:D2}{bban}";
        }
    }
}
