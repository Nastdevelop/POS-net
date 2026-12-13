using Pos.Application.Common;

namespace Pos.Api.Security;

public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private readonly HttpContext? _httpContext = accessor.HttpContext;

    public Guid? UserId
    {
        get
        {
            var value = _httpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            return Guid.TryParse(value, out var id) ? id : null;
        }
    }

    public string? Role => _httpContext?.User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;

    public bool IsAuthenticated => _httpContext?.User.Identity?.IsAuthenticated == true;

    public string? CorrelationId =>
        _httpContext?.Request.Headers["X-Correlation-ID"].FirstOrDefault()
        ?? _httpContext?.TraceIdentifier;
}
