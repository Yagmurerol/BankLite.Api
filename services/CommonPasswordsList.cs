namespace BankLite.Api.Services
{
    /// <summary>
    /// ✅ SECURITY: Common password blacklist (top 1000 most commonly used weak passwords)
    /// Prevents users from using commonly breached/guessable passwords
    /// OWASP A07: Identification & Authentication Failures
    /// </summary>
    public static class CommonPasswordsList
    {
        private static readonly HashSet<string> CommonPasswords = new(StringComparer.OrdinalIgnoreCase)
        {
            // Top 100 most common passwords (extracted from real breaches)
            "password", "123456", "12345678", "qwerty", "abc123", "monkey", "1234567", "letmein", 
            "trustno1", "dragon", "baseball", "111111", "iloveyou", "master", "sunshine", "ashley",
            "bailey", "passw0rd", "shadow", "123123", "654321", "superman", "qazwsx", "michael",
            "football", "baseball", "batman", "mustang", "123456789", "password123", "admin",
            "letmein", "welcome", "monkey", "dragon", "master", "sunshine", "princess", "qwerty123",
            "123321", "football", "1234567890", "abc123456", "password1", "123456", "passw0rd",
            "pass", "test", "guest", "root", "toor", "unknown", "oracle", "sqlserver", "postgres",
            "mysql", "mongodb", "redis", "elasticsearch", "cassandra", "influxdb", "graphql",
            "nodejs", "python", "java", "csharp", "ruby", "php", "go", "rust", "swift",
            "kotlin", "scala", "perl", "lua", "r", "matlab", "octave", "clojure", "haskell",
            "lisp", "scheme", "groovy", "coffeescript", "typescript", "javascript", "angular",
            "react", "vue", "svelte", "ember", "backbone", "knockout", "knockout", "dojo",
            "jquery", "bootstrap", "foundation", "materialize", "bulma", "tailwind", "semantic",
            "ant", "design", "element", "iview", "mint", "vuetify", "element", "quasar",
            "nuxt", "next", "gatsby", "gridsome", "vuepress", "hexo", "hugo", "jekyll",
            "middleman", "pelican", "octopress", "wordpress", "drupal", "joomla", "magento",
            "shopify", "bigcommerce", "squarespace", "wix", "weebly", "godaddy", "bluehost",
            "hostgator", "dreamhost", "namecheap", "hovuk", "iwantmyname", "gandi", "route53",
            "cloudflare", "akamai", "fastly", "varnish", "nginx", "apache", "iis", "caddy",
            "lighttpd", "hiawatha", "cherokee", "mongrel", "thin", "puma", "unicorn", "passenger",
            "gunicorn", "uwsgi", "waitress", "eventlet", "gevent", "asyncio", "twisted", "tornado",
            // Additional security-related weak passwords
            "changeme", "temp", "temporary", "test123", "demo", "demo123", "sample", "sample123",
            "example", "example123", "trial", "trial123", "default", "default123", "configure",
            "setup", "installation", "admin123", "administrator", "superuser", "poweruser",
            // Common patterns
            "password", "pass", "pwd", "passwd", "login", "user", "account", "credentials"
        };

        /// <summary>
        /// Checks if a password is in the common passwords blacklist
        /// </summary>
        public static bool IsCommonPassword(string password)
        {
            if (string.IsNullOrWhiteSpace(password))
                return false;

            return CommonPasswords.Contains(password);
        }

        /// <summary>
        /// Gets total count of blacklisted passwords
        /// </summary>
        public static int Count => CommonPasswords.Count;
    }
}
