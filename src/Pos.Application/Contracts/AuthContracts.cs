namespace Pos.Application.Contracts;

public record LoginRequest(string? Email, string? Password);

public record UserResponse(
    Guid Id,
    string Name,
    string Email,
    string Role,
    bool IsActive,
    DateTime CreatedAt)
{
    public static UserResponse From(Domain.Entities.User user) => new(
        user.Id,
        user.Name,
        user.Email,
        user.Role.ToString(),
        user.IsActive,
        user.CreatedAt);
}

public record AuthResponse(string Token, DateTime ExpiresAt, UserResponse User);
