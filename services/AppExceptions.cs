namespace BankLite.Api.Services
{
    /// <summary>Kullanıcıya olduğu gibi gösterilebilecek iş kuralı hatası (400).</summary>
    public class BusinessException : Exception
    {
        public string? Code { get; }
        public BusinessException(string message, string? code = null) : base(message) => Code = code;
    }

    /// <summary>Kayıt yok veya başkasına ait. İkisi bilerek ayırt edilmez (404).</summary>
    public class NotFoundException : Exception
    {
        public NotFoundException(string message = "Kayıt bulunamadı.") : base(message) { }
    }
}
