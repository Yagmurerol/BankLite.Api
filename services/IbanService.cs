using System.Text;

namespace BankLite.Api.Services
{
    public class IbanService
    {
        private static readonly Random _rng = new();

        // Basit TR IBAN üretimi (MVP). Prod'da resmi algoritma/validasyon gerekli.
        public string GenerateTrIban()
        {
            // TR + 2 checksum + 5 banka + 1 rezerv + 16 hesap numarası = 26 char
            // MVP: checksum'ı random bırakıyoruz, DB unique ile çakışmayı engelliyoruz.
            var checksum = _rng.Next(10, 99).ToString();
            var bank = _rng.Next(10000, 99999).ToString();
            var reserve = _rng.Next(0, 9).ToString();
            var acc = _rng.NextInt64(1000000000000000, 9999999999999999).ToString();

            return $"TR{checksum}{bank}{reserve}{acc}";
        }

        public string Normalize(string iban) => iban.Replace(" ", "").Trim().ToUpperInvariant();

        public bool LooksValidTr(string iban)
        {
            iban = Normalize(iban);
            if (!iban.StartsWith("TR") || iban.Length != 26) return false;
            
            // ✅ SECURITY: Mod97 checksum validation (ISO 13616)
            return ValidateMod97(iban);
        }

        public bool ValidateMod97(string iban)
        {
            iban = Normalize(iban);
            if (iban.Length < 15 || iban.Length > 34) return false;

            // Move country code and check digits to end
            var rearranged = iban.Substring(4) + iban.Substring(0, 4);

            // Replace letters with numbers (A=10, B=11, ..., Z=35)
            var numericString = new StringBuilder();
            foreach (var ch in rearranged)
            {
                if (char.IsDigit(ch))
                    numericString.Append(ch);
                else if (char.IsLetter(ch))
                    numericString.Append((ch - 'A' + 10));
                else
                    return false;
            }

            // Validate using mod 97
            var mod = 0;
            foreach (var digit in numericString.ToString())
            {
                mod = (mod * 10 + (digit - '0')) % 97;
            }

            return mod == 1;
        }
    }
}

