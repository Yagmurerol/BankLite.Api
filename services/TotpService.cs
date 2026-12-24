using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;

namespace BankLite.Api.Services
{
    /// <summary>
    /// Doğrulama uygulamaları (Google Authenticator, Microsoft Authenticator) için RFC 6238 TOTP.
    /// 6 hane, 30 saniye, SHA-1: uygulamaların ortak desteklediği ayar.
    /// </summary>
    public class TotpService
    {
        private const int StepSeconds = 30;
        private const string Base32Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        private readonly IDataProtector _protector;

        public TotpService(IDataProtectionProvider provider)
            => _protector = provider.CreateProtector("BankLite.Totp.v1");

        public byte[] CreateSecret() => RandomNumberGenerator.GetBytes(20);

        public string Protect(byte[] secret) => _protector.Protect(Convert.ToBase64String(secret));

        public byte[] Unprotect(string value) => Convert.FromBase64String(_protector.Unprotect(value));

        /// <summary>
        /// Kod doğruysa zaman adımını, değilse null döndürür. Bir önceki ve sonraki adım da kabul edilir;
        /// lastStep ve öncesi reddedilir.
        /// </summary>
        public long? Verify(byte[] secret, string? code, long lastStep, DateTimeOffset now)
        {
            if (code is null || code.Length != 6 || !code.All(char.IsAsciiDigit)) return null;

            var current = now.ToUnixTimeSeconds() / StepSeconds;
            long? match = null;
            for (var step = current - 1; step <= current + 1; step++)
            {
                var equal = CryptographicOperations.FixedTimeEquals(
                    System.Text.Encoding.ASCII.GetBytes(ComputeCode(secret, step)),
                    System.Text.Encoding.ASCII.GetBytes(code));
                if (equal && step > lastStep) match = step;
            }
            return match;
        }

        public static string ComputeCode(byte[] secret, long step)
        {
            Span<byte> counter = stackalloc byte[8];
            System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(counter, step);
            Span<byte> hash = stackalloc byte[20];
            HMACSHA1.HashData(secret, counter, hash);
            var offset = hash[^1] & 0x0F;
            var number = System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(hash[offset..]) & 0x7FFFFFFF;
            return (number % 1_000_000).ToString("D6");
        }

        public static string ToBase32(byte[] data)
        {
            var result = new System.Text.StringBuilder();
            int buffer = 0, bits = 0;
            foreach (var b in data)
            {
                buffer = (buffer << 8) | b;
                bits += 8;
                while (bits >= 5)
                {
                    bits -= 5;
                    result.Append(Base32Alphabet[(buffer >> bits) & 31]);
                }
            }
            if (bits > 0) result.Append(Base32Alphabet[(buffer << (5 - bits)) & 31]);
            return result.ToString();
        }

        public static string BuildUri(string username, string base32Secret)
            => $"otpauth://totp/BankLite:{Uri.EscapeDataString(username)}?secret={base32Secret}&issuer=BankLite&digits=6&period=30";
    }
}
