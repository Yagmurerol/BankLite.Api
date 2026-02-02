namespace BankLite.Api.Services
{
    /// <summary>
    /// ✅ SECURITY: Safe redirect service with allowlist
    /// Prevents open redirect / phishing attacks by validating redirect URLs
    /// </summary>
    public class RedirectService
    {
        private readonly IConfiguration _cfg;

        public RedirectService(IConfiguration cfg)
        {
            _cfg = cfg;
        }

        /// <summary>
        /// Validates redirect URL against allowlist
        /// </summary>
        /// <param name="targetUrl">URL to redirect to</param>
        /// <returns>True if URL is in allowlist, false otherwise</returns>
        public bool IsAllowedRedirect(string? targetUrl)
        {
            if (string.IsNullOrWhiteSpace(targetUrl))
                return false;

            // Reject absolute URLs with different origins
            if (targetUrl.StartsWith("http://") || targetUrl.StartsWith("https://") || targetUrl.StartsWith("//"))
            {
                var allowedRedirects = _cfg.GetSection("Security:AllowedRedirectUrls").Get<string[]>() ?? Array.Empty<string>();
                return allowedRedirects.Any(allowed => targetUrl.StartsWith(allowed, StringComparison.OrdinalIgnoreCase));
            }

            // Only allow relative URLs starting with /
            return targetUrl.StartsWith("/") && !targetUrl.StartsWith("//");
        }

        /// <summary>
        /// Gets a safe redirect URL or default fallback
        /// </summary>
        public string GetSafeRedirect(string? targetUrl, string defaultUrl = "/")
        {
            return IsAllowedRedirect(targetUrl) ? targetUrl : defaultUrl;
        }
    }
}
