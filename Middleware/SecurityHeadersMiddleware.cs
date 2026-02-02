namespace BankLite.Api.Middleware
{
    /// <summary>
    /// ✅ SECURITY: Global security headers middleware
    /// Adds industry-standard security headers to all HTTP responses
    /// Prevents clickjacking, MIME sniffing, XSS, and other attacks
    /// </summary>
    public class SecurityHeadersMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly IConfiguration _cfg;

        public SecurityHeadersMiddleware(RequestDelegate next, IConfiguration cfg)
        {
            _next = next;
            _cfg = cfg;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            // Prevent Clickjacking attacks (Framing)
            context.Response.Headers.Append("X-Frame-Options", "DENY");

            // Prevent MIME type sniffing
            context.Response.Headers.Append("X-Content-Type-Options", "nosniff");

            // Enable XSS Protection in older browsers
            context.Response.Headers.Append("X-XSS-Protection", "1; mode=block");

            // Strict Transport Security (HSTS) - enforce HTTPS
            var hstsMaxAge = _cfg.GetValue<int>("Security:HstsMaxAgeSeconds", 31536000);
            var hstsIncludeSubDomains = _cfg.GetValue<bool>("Security:HstsIncludeSubDomains", true);
            var hstsValue = $"max-age={hstsMaxAge}";
            if (hstsIncludeSubDomains)
                hstsValue += "; includeSubDomains";
            if (_cfg.GetValue<bool>("Security:HstsPreload", false))
                hstsValue += "; preload";
            context.Response.Headers.Append("Strict-Transport-Security", hstsValue);

            // Content Security Policy - restrict resource loading
            var cspDirective = _cfg.GetValue<string>("Security:ContentSecurityPolicy")
                ?? "default-src 'self'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; font-src 'self'; connect-src 'self';";
            context.Response.Headers.Append("Content-Security-Policy", cspDirective);

            // Referrer Policy - control referrer information
            context.Response.Headers.Append("Referrer-Policy", "strict-origin-when-cross-origin");

            // Permissions Policy (formerly Feature Policy) - disable unnecessary APIs
            context.Response.Headers.Append("Permissions-Policy", "camera=(), microphone=(), geolocation=(), payment=()");

            // Remove server identification
            context.Response.Headers.Remove("Server");
            context.Response.Headers.Remove("X-Powered-By");

            await _next(context);
        }
    }
}
