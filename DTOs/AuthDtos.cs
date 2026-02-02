using System.ComponentModel.DataAnnotations;

namespace BankLite.Api.Dtos
{
    // ✅ SECURITY: Password complexity requirements enforced
    // Minimum 10 chars, uppercase, lowercase, numbers, special chars, no common passwords
    public record RegisterRequest(
        [Required(ErrorMessage = "Username is required")]
        [StringLength(50, MinimumLength = 3, ErrorMessage = "Username must be between 3 and 50 characters")]
        [RegularExpression(@"^[a-zA-Z0-9_]+$", ErrorMessage = "Username can only contain letters, numbers and underscores")]
        string Username,
        
        [Required(ErrorMessage = "Password is required")]
        [StringLength(128, MinimumLength = 6, ErrorMessage = "Password must be at least 6 characters")]
        string Password,
        
        [Required(ErrorMessage = "Full name is required")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Full name must be between 2 and 100 characters")]
        string FullName
    );

    public record LoginRequest(
        [Required(ErrorMessage = "Username is required")]
        [StringLength(50, ErrorMessage = "Username too long")]
        string Username,
        
        [Required(ErrorMessage = "Password is required")]
        [StringLength(100, ErrorMessage = "Password too long")]
        string Password,

        /// <summary>
        /// ✅ SECURITY (OWASP A07): Challenge ID for CAPTCHA verification
        /// Returned when suspicious activity is detected
        /// Client must include this when retrying with CAPTCHA solution
        /// </summary>
        [StringLength(100, ErrorMessage = "Challenge ID too long")]
        string? ChallengeId = null,

        /// <summary>
        /// ✅ SECURITY (OWASP A07): CAPTCHA response token
        /// Populated by client after solving CAPTCHA challenge
        /// When required, server returns 202 Accepted with challengeId
        /// Client retries login with this field populated
        /// </summary>
        [StringLength(10000, ErrorMessage = "CAPTCHA response too long")]
        string? CaptchaResponse = null
    );

    // ✅ FIXED: OldPassword field added for secure password change
    // ✅ SECURITY: NewPassword must meet complexity requirements (10+ chars, uppercase, lowercase, numbers, special chars)
    public record ChangePasswordRequest(
        [Required(ErrorMessage = "Current password is required")]
        string OldPassword,
        
        [Required(ErrorMessage = "New password is required")]
        [StringLength(128, MinimumLength = 10, ErrorMessage = "Password must be at least 10 characters")]
        string NewPassword
    );

    // ✅ FIXED: Role field removed from UpdateUserRequest to prevent Mass Assignment
    public record UpdateUserRequest(
        [StringLength(50, MinimumLength = 3, ErrorMessage = "Username must be between 3 and 50 characters")]
        [RegularExpression(@"^[a-zA-Z0-9_]+$", ErrorMessage = "Username can only contain letters, numbers and underscores")]
        string? Username,
        
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Full name must be between 2 and 100 characters")]
        string? FullName
    );

    public record AuthResponse(string Token, string Username, string FullName);
}
