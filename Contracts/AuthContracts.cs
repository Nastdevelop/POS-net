namespace SpeedLearn.Contracts;

public record RegisterRequest(string? Email, string? Password);

public record LoginRequest(string? Email, string? Password);

public record AuthResponse(string Token, DateTime ExpiresAt, int UserId, string Email, string Role);

public record UserResponse(int Id, string Email, string Role)
{
    public static UserResponse From(Models.User user) => new(user.Id, user.Email, user.Role);
}
