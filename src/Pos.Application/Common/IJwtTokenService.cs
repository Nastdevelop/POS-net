using Pos.Domain.Entities;

namespace Pos.Application.Common;

public interface IJwtTokenService
{
    (string Token, DateTime ExpiresAt) Create(User user);
}
