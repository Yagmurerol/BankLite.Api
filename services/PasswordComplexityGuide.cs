namespace BankLite.Api.Services
{
    /// <summary>
    /// ✅ SECURITY: Password Complexity & History Implementation Guide
    /// OWASP A07 – Identification & Authentication Failures
    /// 
    /// Implementation Details:
    /// 1. Minimum length: 10 characters (prevents short weak passwords)
    /// 2. Uppercase: At least 1 letter A-Z (prevents all-lowercase)
    /// 3. Lowercase: At least 1 letter a-z (prevents all-uppercase)
    /// 4. Numbers: At least 1 digit 0-9 (prevents letter-only passwords)
    /// 5. Special characters: At least 1 (!@#$%^&*) (increases entropy significantly)
    /// 6. Common password blacklist: Rejects 100+ most common weak passwords
    /// 7. Sequential detection: Rejects patterns like 123, abc, qwerty
    /// 8. Repeating detection: Rejects patterns like aaaa or 1111
    /// 9. Password history: Last 5 passwords stored (prevents immediate reuse)
    /// 10. Maximum length: 128 characters (prevents DoS via hashing)
    /// 
    /// Database Changes:
    /// - User.PasswordHistory field added (comma-separated hash list, last 5 kept)
    /// - Migration: 20260130_AddPasswordComplexityAndHistory
    /// 
    /// Validation Flow:
    /// 1. RegisterRequest → Register endpoint → ValidateComplexity()
    ///    → CommonPasswordsList.IsCommonPassword()
    ///    → PasswordValidator.Validate()
    ///    → BCrypt hash & store
    /// 
    /// 2. ChangePasswordRequest → ChangePassword endpoint
    ///    → Old password verification
    ///    → ValidateComplexity()
    ///    → HasBeenUsedBefore() (check password history)
    ///    → Prevent current password reuse
    ///    → AddToHistory()
    ///    → BCrypt hash & update
    /// 
    /// Example Passwords:
    /// ❌ REJECTED:
    /// - "password" (too common)
    /// - "Pass123" (too short, no special char)
    /// - "UPPERCASE123" (no lowercase)
    /// - "lowercase123!" (no uppercase)
    /// - "NoNumbers!" (no digits)
    /// - "NoSpecial123" (no special char)
    /// - "MyPass123" (< 10 chars)
    /// - "Abcd1234567!" (sequential a-d)
    /// - "Password1111!" (4x repeating)
    /// 
    /// ✅ ACCEPTED:
    /// - "MyBank@2024" (11 chars, upper, lower, number, special)
    /// - "SecurePass$123" (14 chars, all requirements met)
    /// - "U$er@Login2024!" (15 chars, high entropy)
    /// 
    /// API Error Responses:
    /// ```json
    /// {
    ///   "error": "Password does not meet complexity requirements",
    ///   "details": [
    ///     "Password must be at least 10 characters long",
    ///     "Password must contain at least one special character (!@#$%^&* etc.)"
    ///   ]
    /// }
    /// 
    /// {
    ///   "error": "This password has been used recently. Please choose a new password"
    /// }
    /// ```
    /// 
    /// Security Benefits:
    /// ✓ Prevents dictionary attacks (common password blacklist)
    /// ✓ Prevents brute force attacks (min 10 chars, special chars → high entropy)
    /// ✓ Prevents pattern attacks (sequential & repeating detection)
    /// ✓ Prevents password reuse (history keeps last 5)
    /// ✓ Prevents weak passwords (complexity enforced on registration & change)
    /// ✓ Complies with NIST SP 800-63B (modern password guidelines)
    /// ✓ Exceeds common industry standards (10+ chars vs typical 8)
    /// 
    /// Testing Checklist:
    /// ☐ Registration with weak password → rejected with error details
    /// ☐ Registration with common password ("password", "123456") → rejected
    /// ☐ Registration with valid password → accepted
    /// ☐ Change password with weak password → rejected with error details
    /// ☐ Change password with previous password → rejected (reuse prevention)
    /// ☐ Change password with old password → accepted
    /// ☐ Login with legacy SHA256 hash → auto-upgrades to BCrypt
    /// ☐ Change password multiple times → history prevents immediate reuse
    /// 
    /// Future Enhancements:
    /// - Integrate with HaveIBeenPwned API for real-time breach checking
    /// - Add password expiration policies (e.g., change every 90 days)
    /// - Add account lockout after N failed attempts
    /// - Add password breach notifications
    /// - Add two-factor authentication requirement for sensitive changes
    /// </summary>
    public static class PasswordComplexityGuide
    {
        // This class is for documentation only
        // Actual implementation is in:
        // - CommonPasswordsList.cs
        // - PasswordValidator.cs
        // - PasswordService.cs (ValidateComplexity, HasBeenUsedBefore, AddToHistory)
        // - AuthController.cs (Register, ChangePassword)
        // - User.cs (PasswordHistory field)
        // - AuthDtos.cs (validation attributes)
    }
}
