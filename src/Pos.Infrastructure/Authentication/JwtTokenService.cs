using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using Pos.Application.Common;
using Pos.Domain.Entities;

namespace Pos.Infrastructure.Authentication;

public sealed class JwtOptions
{
    public required string Key { get; init; }

    public string Issuer { get; init; } = "restaurant-pos";

    public string Audience { get; init; } = "restaurant-pos-client";

    public int ExpiresMinutes { get; init; } = 60;

    public static JwtOptions FromEnvironment()
    {
        var key = Environment.GetEnvironmentVariable("JWT_KEY");

        if (string.IsNullOrWhiteSpace(key) || key.Length < 32)
        {
            throw new InvalidOperationException(
                "JWT_KEY is not set or shorter than 32 characters. Set a strong random value in .env (see .env.example).");
        }

        return new JwtOptions
        {
            Key = key,
            Issuer = GetOrDefault("JWT_ISSUER", "restaurant-pos"),
            Audience = GetOrDefault("JWT_AUDIENCE", "restaurant-pos-client"),
            ExpiresMinutes = int.TryParse(GetOrDefault("JWT_EXPIRES_MINUTES", "60"), out var minutes) && minutes > 0
                ? minutes
                : 60,
        };
    }

    private static string GetOrDefault(string name, string fallback) =>
        Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : fallback;
}

public sealed class JwtTokenService(JwtOptions options) : IJwtTokenService
{
    public (string Token, DateTime ExpiresAt) Create(User user)
    {
        var expiresAt = DateTime.UtcNow.AddMinutes(options.ExpiresMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(JwtRegisteredClaimNames.Email, user.Email),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.Name),
            new(ClaimTypes.Role, user.Role.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
        };

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(options.Key)),
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: options.Issuer,
            audience: options.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiresAt,
            signingCredentials: credentials);

        return (new JwtSecurityTokenHandler().WriteToken(token), expiresAt);
    }
}
