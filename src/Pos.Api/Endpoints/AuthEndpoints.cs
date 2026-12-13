using System.Security.Claims;
using Pos.Application.Common;
using Pos.Application.Contracts;
using Pos.Application.Services;

namespace Pos.Api.Endpoints;

internal static class EndpointHelpers
{
    public static Guid GetUserId(this ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return Guid.TryParse(value, out var userId)
            ? userId
            : throw PosException.Unauthorized();
    }

    public static string? GetOrderAccessToken(this HttpRequest request) =>
        request.Headers["X-Order-Token"].FirstOrDefault();
}

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/auth").WithTags("Auth");

        group.MapPost("/login", async (LoginRequest request, AuthService auth, CancellationToken cancellationToken) =>
                Results.Ok(await auth.LoginAsync(request, cancellationToken)))
            .AllowAnonymous()
            .WithName("Login")
            .WithSummary("Login as Manager or Cashier and receive a JWT.");

        group.MapGet("/me", async (ClaimsPrincipal principal, AuthService auth, CancellationToken cancellationToken) =>
                Results.Ok(await auth.MeAsync(principal.GetUserId(), cancellationToken)))
            .RequireAuthorization()
            .WithName("Me")
            .WithSummary("Get the current authenticated user.");

        return app;
    }
}
