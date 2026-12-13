using Microsoft.EntityFrameworkCore;
using Pos.Application.Common;
using Pos.Application.Contracts;
using Pos.Domain.Entities;
using Pos.Domain.Enums;

namespace Pos.Application.Services;

public sealed class CashierService(IPosDbContext db, AuditService audit)
{
    public async Task<IReadOnlyList<CashierResponse>> ListAsync(CancellationToken cancellationToken = default)
    {
        var cashiers = await db.Users.AsNoTracking()
            .Where(user => user.Role == UserRole.Cashier)
            .OrderBy(user => user.Name)
            .ToListAsync(cancellationToken);

        return cashiers.Select(CashierResponse.From).ToList();
    }

    public async Task<CashierResponse> CreateAsync(Guid actorId, CashierRequest request, CancellationToken cancellationToken = default)
    {
        var errors = new Dictionary<string, string[]>();
        var name = request.Name?.Trim();
        var email = request.Email?.Trim().ToLowerInvariant();

        if (string.IsNullOrWhiteSpace(name))
        {
            errors["name"] = ["Name is required."];
        }

        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
        {
            errors["email"] = ["A valid email address is required."];
        }

        if (request.Password is null || request.Password.Length < 8)
        {
            errors["password"] = ["Password must be at least 8 characters long."];
        }

        if (errors.Count > 0)
        {
            throw PosException.Validation(errors);
        }

        if (await db.Users.AnyAsync(user => user.Email == email, cancellationToken))
        {
            throw PosException.Conflict("Email is already registered.");
        }

        var now = DateTime.UtcNow;
        var cashier = new User
        {
            Name = name!,
            Email = email!,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password!),
            Role = UserRole.Cashier,
            IsActive = request.IsActive,
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.Users.Add(cashier);
        audit.Log(actorId, "cashier.created", nameof(User), cashier.Id, $"Cashier '{cashier.Email}' created.");
        await db.SaveChangesAsync(cancellationToken);

        return CashierResponse.From(cashier);
    }

    public async Task<CashierResponse> UpdateAsync(Guid actorId, Guid id, CashierRequest request, CancellationToken cancellationToken = default)
    {
        var cashier = await db.Users.SingleOrDefaultAsync(
            candidate => candidate.Id == id && candidate.Role == UserRole.Cashier,
            cancellationToken) ?? throw PosException.NotFound("Cashier not found.");

        var name = request.Name?.Trim();
        var email = request.Email?.Trim().ToLowerInvariant();

        var errors = new Dictionary<string, string[]>();
        if (string.IsNullOrWhiteSpace(name))
        {
            errors["name"] = ["Name is required."];
        }

        if (string.IsNullOrWhiteSpace(email) || !email.Contains('@'))
        {
            errors["email"] = ["A valid email address is required."];
        }

        if (errors.Count > 0)
        {
            throw PosException.Validation(errors);
        }

        if (await db.Users.AnyAsync(
                user => user.Email == email && user.Id != id,
                cancellationToken))
        {
            throw PosException.Conflict("Email is already registered.");
        }

        if (!string.IsNullOrEmpty(request.Password) && request.Password.Length < 8)
        {
            throw PosException.Validation(new Dictionary<string, string[]>
            {
                ["password"] = ["Password must be at least 8 characters long."],
            });
        }

        cashier.Name = name!;
        cashier.Email = email!;
        cashier.IsActive = request.IsActive;
        cashier.UpdatedAt = DateTime.UtcNow;

        if (!string.IsNullOrEmpty(request.Password))
        {
            cashier.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password);
        }

        audit.Log(actorId, "cashier.updated", nameof(User), cashier.Id, $"Cashier '{cashier.Email}' updated.");
        await db.SaveChangesAsync(cancellationToken);

        return CashierResponse.From(cashier);
    }
}
