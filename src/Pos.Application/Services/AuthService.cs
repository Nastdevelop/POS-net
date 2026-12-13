using Microsoft.EntityFrameworkCore;
using Pos.Application.Common;
using Pos.Application.Contracts;

namespace Pos.Application.Services;

public sealed class AuthService(IPosDbContext db, IJwtTokenService jwtTokenService)
{
    public async Task<AuthResponse> LoginAsync(LoginRequest request, CancellationToken cancellationToken = default)
    {
        var email = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;

        if (email.Length == 0 || string.IsNullOrEmpty(request.Password))
        {
            throw PosException.Unauthorized("Email and password are required.");
        }

        var user = await db.Users.SingleOrDefaultAsync(candidate => candidate.Email == email, cancellationToken);

        if (user is null ||
            !user.IsActive ||
            !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            throw PosException.Unauthorized("Invalid email or password.");
        }

        var (token, expiresAt) = jwtTokenService.Create(user);

        return new AuthResponse(token, expiresAt, UserResponse.From(user));
    }

    public async Task<UserResponse> MeAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(candidate => candidate.Id == userId, cancellationToken)
            ?? throw PosException.NotFound("User not found.");

        return UserResponse.From(user);
    }
}
