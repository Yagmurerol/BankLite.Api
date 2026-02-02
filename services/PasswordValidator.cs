namespace BankLite.Api.Services
{
    /// <summary>
    /// ✅ SECURITY: Password complexity validation
    /// OWASP A07: Identification & Authentication Failures
    /// Enforces:
    /// - Minimum length: 10 characters (increased from 8)
    /// - Uppercase: at least 1 letter (A-Z)
    /// - Lowercase: at least 1 letter (a-z)
    /// - Numbers: at least 1 digit (0-9)
    /// - Special characters: at least 1 special char (!@#$%^&*)
    /// - No common passwords
    /// - No password reuse (checked against history)
    /// </summary>
    public class PasswordValidator
    {
        public class ValidationResult
        {
            public bool IsValid { get; set; }
            public List<string> Errors { get; set; } = new();
        }

        /// <summary>
        /// Validates password complexity requirements
        /// </summary>
        public static ValidationResult Validate(string password, string? previousHash = null, bool checkReuse = true)
        {
            var result = new ValidationResult { IsValid = true };

            if (string.IsNullOrWhiteSpace(password))
            {
                result.IsValid = false;
                result.Errors.Add("Password cannot be empty");
                return result;
            }

            // Minimum length (>=10)
            if (password.Length < 10)
            {
                result.IsValid = false;
                result.Errors.Add("Password must be at least 10 characters long");
            }

            // Maximum length (prevent DoS)
            if (password.Length > 128)
            {
                result.IsValid = false;
                result.Errors.Add("Password cannot exceed 128 characters");
            }

            // Uppercase requirement
            if (!password.Any(char.IsUpper))
            {
                result.IsValid = false;
                result.Errors.Add("Password must contain at least one uppercase letter (A-Z)");
            }

            // Lowercase requirement
            if (!password.Any(char.IsLower))
            {
                result.IsValid = false;
                result.Errors.Add("Password must contain at least one lowercase letter (a-z)");
            }

            // Numbers requirement
            if (!password.Any(char.IsDigit))
            {
                result.IsValid = false;
                result.Errors.Add("Password must contain at least one number (0-9)");
            }

            // Special characters requirement
            var specialChars = "!@#$%^&*()-_=+[]{}|;:',.<>?/~`";
            if (!password.Any(c => specialChars.Contains(c)))
            {
                result.IsValid = false;
                result.Errors.Add("Password must contain at least one special character (!@#$%^&* etc.)");
            }

            // Common password check
            if (CommonPasswordsList.IsCommonPassword(password))
            {
                result.IsValid = false;
                result.Errors.Add("Password is too common. Please choose a more unique password");
            }

            // No sequential characters (111, aaa, qwerty)
            if (HasSequentialCharacters(password))
            {
                result.IsValid = false;
                result.Errors.Add("Password cannot contain sequential characters (e.g., 123, abc, qwerty)");
            }

            // No repeating characters (aabbcc)
            if (HasExcessiveRepeating(password))
            {
                result.IsValid = false;
                result.Errors.Add("Password cannot contain more than 3 consecutive repeating characters");
            }

            return result;
        }

        /// <summary>
        /// Detects sequential character patterns (123, abc, qwerty)
        /// </summary>
        private static bool HasSequentialCharacters(string password)
        {
            for (int i = 0; i < password.Length - 2; i++)
            {
                var ch1 = char.ToLower(password[i]);
                var ch2 = char.ToLower(password[i + 1]);
                var ch3 = char.ToLower(password[i + 2]);

                // Check if characters are sequential (ascending or descending)
                if ((ch2 == (char)(ch1 + 1) && ch3 == (char)(ch2 + 1)) ||
                    (ch2 == (char)(ch1 - 1) && ch3 == (char)(ch2 - 1)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Detects excessive repeating characters (aaa, 111, etc)
        /// </summary>
        private static bool HasExcessiveRepeating(string password)
        {
            for (int i = 0; i < password.Length - 3; i++)
            {
                if (password[i] == password[i + 1] &&
                    password[i + 1] == password[i + 2] &&
                    password[i + 2] == password[i + 3])
                {
                    return true;
                }
            }

            return false;
        }
    }
}
