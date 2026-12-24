namespace BankLite.Api.Services
{
    public class IbanService
    {
        public string Normalize(string? iban) => (iban ?? "").Replace(" ", "").Trim().ToUpperInvariant();

        /// <summary>TR IBAN: 26 karakter, TR + 24 rakam, mod 97 kontrolü (ISO 13616).</summary>
        public bool IsValidTr(string? iban)
        {
            var value = Normalize(iban);
            if (value.Length != 26 || !value.StartsWith("TR", StringComparison.Ordinal)) return false;
            if (!value.AsSpan(2).ToString().All(char.IsAsciiDigit)) return false;

            var mod = 0;
            foreach (var digit in value[4..] + "2927" + value[2..4])
                mod = (mod * 10 + (digit - '0')) % 97;
            return mod == 1;
        }
    }
}
