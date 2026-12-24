using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using BankLite.Api.Models;
using Microsoft.IdentityModel.Tokens;

namespace BankLite.Api.Services
{
    public record JwtSettings(SymmetricSecurityKey Key, string Issuer, string Audience, int ExpiresMinutes);

    public class JwtService
    {
        public const string SessionVersionClaim = "sv";
        private readonly JwtSettings _settings;

        public JwtService(JwtSettings settings) => _settings = settings;

        public (string Token, DateTime ExpiresAt) CreateToken(User user)
        {
            var expiresAt = DateTime.UtcNow.AddMinutes(_settings.ExpiresMinutes);
            var token = new JwtSecurityToken(
                issuer: _settings.Issuer,
                audience: _settings.Audience,
                claims: new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                    new Claim(ClaimTypes.Role, user.Role),
                    new Claim(SessionVersionClaim, user.SessionVersion.ToString())
                },
                expires: expiresAt,
                signingCredentials: new SigningCredentials(_settings.Key, SecurityAlgorithms.HmacSha256));

            return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
        }
    }
}
