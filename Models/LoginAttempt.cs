namespace BankLite.Api.Models;

/// <summary>
/// ✅ SECURITY (OWASP A07): Tracks failed login attempts per IP+Username
/// Used to implement brute force protection:
/// - Rate limiting (max attempts per timeframe)
/// - Temporary account lockout (exponential backoff)
/// - IP-based blocking
/// - CAPTCHA challenge requirements
/// - Suspicious activity alerting
/// </summary>
public class LoginAttempt
{
    public int Id { get; set; }

    /// <summary>
    /// Username that was attempted. Allows tracking attempts even if account doesn't exist
    /// (prevents timing attacks that reveal valid usernames)
    /// </summary>
    public string Username { get; set; } = default!;

    /// <summary>
    /// Client IP address. Format: IPv4 or IPv6
    /// Multiple IPs per account = distributed attack
    /// One IP, many accounts = credential stuffing
    /// </summary>
    public string IpAddress { get; set; } = default!;

    /// <summary>
    /// Timestamp of this failed attempt (UTC)
    /// Used to calculate elapsed time since first/last attempt
    /// </summary>
    public DateTime AttemptedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Attempt count for this IP+Username pair
    /// Resets after successful login or lockout expiration
    /// </summary>
    public int AttemptCount { get; set; } = 1;

    /// <summary>
    /// When account will be unlocked after lockout
    /// NULL = not locked out
    /// DateTime.UtcNow > LockedUntil = lockout expired (can retry)
    /// </summary>
    public DateTime? LockedUntil { get; set; }

    /// <summary>
    /// Reason for lockout (for logging/monitoring)
    /// - "TooManyAttempts": Failed attempts exceeded threshold
    /// - "SuspiciousActivity": Pattern detected (e.g., rapid attempts from multiple IPs)
    /// - "AdminManual": Manually locked by admin (LockedUntil = far future)
    /// </summary>
    public string? LockoutReason { get; set; }

    /// <summary>
    /// Whether user was prompted for CAPTCHA
    /// Used to determine if CAPTCHA was bypassed (suspicious)
    /// </summary>
    public bool CaptchaRequired { get; set; } = false;

    /// <summary>
    /// Whether CAPTCHA was solved (if required)
    /// NULL = not required yet
    /// true = solved correctly
    /// false = invalid/missing (counts as failed attempt)
    /// </summary>
    public bool? CaptchaSolved { get; set; }

    /// <summary>
    /// User-Agent header from the login attempt
    /// Helps identify automated attacks (bots often have consistent User-Agent)
    /// </summary>
    public string? UserAgent { get; set; }

    /// <summary>
    /// Geolocation of IP (country code, e.g., "TR", "US")
    /// Can be used to detect impossible travel or unusual locations
    /// </summary>
    public string? Country { get; set; }

    /// <summary>
    /// Security flags for this attempt
    /// Example: "new_device", "unusual_location", "rapid_attempts", "credential_stuffing_detected"
    /// </summary>
    public string SecurityFlags { get; set; } = ""; // Pipe-separated: "flag1|flag2|flag3"
}

/// <summary>
/// Login attempt status (not persisted, used in responses)
/// </summary>
public enum LoginAttemptStatus
{
    Success = 0,              // Credentials valid, user logged in
    InvalidCredentials = 1,   // Wrong password or username doesn't exist
    AccountLocked = 2,        // Account temporarily locked (too many attempts)
    CaptchaRequired = 3,      // CAPTCHA challenge required (suspicious activity detected)
    IpBlocked = 4,            // IP address blocked due to excessive attempts
    SuspiciousActivity = 5    // Detected potential attack (unusual pattern)
}
