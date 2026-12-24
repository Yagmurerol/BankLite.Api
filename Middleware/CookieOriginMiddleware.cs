namespace BankLite.Api.Middleware
{
    /// <summary>
    /// CSRF koruması. Oturum çerezi SameSite=Strict; bu katman ayrıca veri değiştiren isteklerde
    /// Origin başlığının izinli adreslerden biri olmasını şart koşar.
    /// </summary>
    public class CookieOriginMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly HashSet<string> _allowed;

        public CookieOriginMiddleware(RequestDelegate next, IConfiguration cfg)
        {
            _next = next;
            _allowed = new HashSet<string>(cfg.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
        }

        public async Task InvokeAsync(HttpContext context)
        {
            var request = context.Request;
            var safe = HttpMethods.IsGet(request.Method) || HttpMethods.IsHead(request.Method) || HttpMethods.IsOptions(request.Method);
            var origin = request.Headers.Origin.ToString();

            if (!safe && origin.Length > 0 && !_allowed.Contains(origin)
                && !string.Equals(origin, $"{request.Scheme}://{request.Host}", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status403Forbidden;
                await context.Response.WriteAsJsonAsync(new { error = "Bu adresten istek kabul edilmiyor." });
                return;
            }

            await _next(context);
        }
    }
}
