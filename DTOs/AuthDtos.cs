using System.ComponentModel.DataAnnotations;

namespace BankLite.Api.Dtos
{
    public record RegisterRequest(
        [Required, StringLength(50, MinimumLength = 3), RegularExpression("^[a-zA-Z0-9_]+$", ErrorMessage = "Kullanıcı adında yalnızca harf, rakam ve alt çizgi olabilir.")]
        string Username,
        [Required, StringLength(128)] string Password,
        [Required, StringLength(100, MinimumLength = 2)] string FullName);

    public record LoginRequest(
        [Required, StringLength(50)] string Username,
        [Required, StringLength(128)] string Password,
        [StringLength(6)] string? Code = null);

    public record ChangePasswordRequest(
        [Required, StringLength(128)] string OldPassword,
        [Required, StringLength(128)] string NewPassword);

    public record TwoFactorSetupRequest([Required, StringLength(128)] string Password);

    public record TwoFactorCodeRequest([Required, StringLength(6, MinimumLength = 6)] string Code);

    public record TwoFactorDisableRequest(
        [Required, StringLength(128)] string Password,
        [Required, StringLength(6, MinimumLength = 6)] string Code);

    public record UpdateProfileRequest([Required, StringLength(100, MinimumLength = 2)] string FullName);

    public record UserResponse(string Username, string FullName, bool TwoFactorEnabled);
}
