using Microsoft.EntityFrameworkCore;
using Pos.Application.Common;
using Pos.Application.Contracts;
using Pos.Domain.Entities;

namespace Pos.Application.Services;

public sealed class MenuService(IPosDbContext db, AuditService audit)
{
    public async Task<IReadOnlyList<MenuResponse>> ListAsync(bool includeUnavailable, CancellationToken cancellationToken = default)
    {
        var query = db.Menus.AsNoTracking().Include(menu => menu.Category).AsQueryable();
        if (!includeUnavailable)
        {
            query = query.Where(menu => menu.IsAvailable && menu.Category!.IsActive);
        }

        var menus = await query
            .OrderBy(menu => menu.Category!.Name)
            .ThenBy(menu => menu.Name)
            .ToListAsync(cancellationToken);

        return menus.Select(MenuResponse.From).ToList();
    }

    public async Task<MenuResponse> CreateAsync(Guid actorId, MenuRequest request, CancellationToken cancellationToken = default)
    {
        var name = Validate(request);
        var category = await db.Categories.SingleOrDefaultAsync(candidate => candidate.Id == request.CategoryId, cancellationToken)
            ?? throw PosException.Validation(new Dictionary<string, string[]>
            {
                ["categoryId"] = ["Category not found."],
            });

        var now = DateTime.UtcNow;
        var menu = new Menu
        {
            CategoryId = category.Id,
            Category = category,
            Name = name,
            Description = request.Description?.Trim(),
            Price = request.Price,
            ImageUrl = request.ImageUrl?.Trim(),
            IsAvailable = request.IsAvailable,
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.Menus.Add(menu);
        audit.Log(actorId, "menu.created", nameof(Menu), menu.Id, $"Menu '{menu.Name}' created.");
        await db.SaveChangesAsync(cancellationToken);

        return MenuResponse.From(menu);
    }

    public async Task<MenuResponse> UpdateAsync(Guid actorId, Guid id, MenuRequest request, CancellationToken cancellationToken = default)
    {
        var name = Validate(request);
        var menu = await db.Menus.Include(candidate => candidate.Category)
            .SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken)
            ?? throw PosException.NotFound("Menu not found.");

        if (menu.CategoryId != request.CategoryId)
        {
            var category = await db.Categories.SingleOrDefaultAsync(candidate => candidate.Id == request.CategoryId, cancellationToken)
                ?? throw PosException.Validation(new Dictionary<string, string[]>
                {
                    ["categoryId"] = ["Category not found."],
                });

            menu.CategoryId = category.Id;
            menu.Category = category;
        }

        menu.Name = name;
        menu.Description = request.Description?.Trim();
        menu.Price = request.Price;
        menu.ImageUrl = request.ImageUrl?.Trim();
        menu.IsAvailable = request.IsAvailable;
        menu.UpdatedAt = DateTime.UtcNow;

        audit.Log(actorId, "menu.updated", nameof(Menu), menu.Id, $"Menu '{menu.Name}' updated.");
        await db.SaveChangesAsync(cancellationToken);

        return MenuResponse.From(menu);
    }

    public async Task DeactivateAsync(Guid actorId, Guid id, CancellationToken cancellationToken = default)
    {
        var menu = await db.Menus.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken)
            ?? throw PosException.NotFound("Menu not found.");

        menu.IsAvailable = false;
        menu.UpdatedAt = DateTime.UtcNow;

        audit.Log(actorId, "menu.deactivated", nameof(Menu), menu.Id, $"Menu '{menu.Name}' deactivated.");
        await db.SaveChangesAsync(cancellationToken);
    }

    private static string Validate(MenuRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (string.IsNullOrWhiteSpace(request.Name))
        {
            errors["name"] = ["Name is required."];
        }

        if (request.Price < 0)
        {
            errors["price"] = ["Price cannot be negative."];
        }

        if (errors.Count > 0)
        {
            throw PosException.Validation(errors);
        }

        return request.Name!.Trim();
    }
}
