namespace Pos.Application.Common;

public interface ICurrentUser
{
    Guid? UserId { get; }

    string? Role { get; }

    bool IsAuthenticated { get; }

    string? CorrelationId { get; }
}
