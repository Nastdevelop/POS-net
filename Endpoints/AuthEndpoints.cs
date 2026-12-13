using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using SpeedLearn.Contracts;
using SpeedLearn.Data;
using SpeedLearn.Models;
using SpeedLearn.Services;

namespace SpeedLearn.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/register", RegisterAsync)
            .AllowAnonymous()
            .WithName("Register")
            .WithSummary("Register a new user")
            .Produces<UserResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status409Conflict);

        group.MapPost("/login", LoginAsync)
            .AllowAnonymous()
            .WithName("Login")
            .WithSummary("Login and get a JWT")
            .Produces<AuthResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapGet("/me", MeAsync)
            .RequireAuthorization()
            .WithName("Me")
            .WithSummary("Get the current user")
            .Produces<UserResponse>()
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        return app;
    }

    private static async Task<IResult> RegisterAsync(RegisterRequest request, AppDbContext db)
    {
        var errors = new Dictionary<string, string[]>();

        var email = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;
        if (!IsValidEmail(email))
        {
            errors["email"] = ["A valid email address is required."];
        }

        if (request.Password is null || request.Password.Length < 8)
        {
            errors["password"] = ["Password must be at least 8 characters long."];
        }

        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        if (await db.Users.AnyAsync(user => user.Email == email))
        {
            return Results.Conflict(new { message = "Email is already registered." });
        }

        var user = new User
        {
            Email = email,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password!),
            Role = Roles.User,
        };

        db.Users.Add(user);
        await db.SaveChangesAsync();

        return Results.Created("/api/auth/me", UserResponse.From(user));
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request,
        AppDbContext db,
        JwtTokenService tokenService)
    {
        var email = request.Email?.Trim().ToLowerInvariant() ?? string.Empty;

        if (email.Length == 0 || string.IsNullOrEmpty(request.Password))
        {
            return Results.Unauthorized();
        }

        var user = await db.Users.SingleOrDefaultAsync(candidate => candidate.Email == email);

        if (user is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
        {
            return Results.Unauthorized();
        }

        var (token, expiresAt) = tokenService.Create(user);

        return Results.Ok(new AuthResponse(token, expiresAt, user.Id, user.Email, user.Role));
    }

    private static async Task<IResult> MeAsync(ClaimsPrincipal principal, AppDbContext db)
    {
        if (!int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            return Results.Unauthorized();
        }

        var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(candidate => candidate.Id == userId);

        return user is null ? Results.NotFound() : Results.Ok(UserResponse.From(user));
    }

    private static bool IsValidEmail(string email) =>
        email.Length > 3 &&
        email.IndexOf('@') > 0 &&
        email.LastIndexOf('.') > email.IndexOf('@') + 1 &&
        !email.Any(char.IsWhiteSpace);
}
