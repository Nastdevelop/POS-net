using Microsoft.EntityFrameworkCore;
using Pos.Application.Common;
using Pos.Application.Contracts;
using Pos.Domain.Entities;

namespace Pos.Application.Services;

public sealed class CategoryService(IPosDbContext db, AuditService audit)
{
    public async Task<IReadOnlyList<CategoryResponse>> ListAsync(bool includeInactive, CancellationToken cancellationToken = default)
    {
        var query = db.Categories.AsNoTracking();
        if (!includeInactive)
        {
            query = query.Where(category => category.IsActive);
        }

        var categories = await query.OrderBy(category => category.Name).ToListAsync(cancellationToken);
        return categories.Select(CategoryResponse.From).ToList();
    }

    public async Task<CategoryResponse> CreateAsync(Guid actorId, CategoryRequest request, CancellationToken cancellationToken = default)
    {
        var name = Validate(request);
        var now = DateTime.UtcNow;
        var category = new Category
        {
            Name = name,
            Description = request.Description?.Trim(),
            IsActive = request.IsActive,
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.Categories.Add(category);
        audit.Log(actorId, "category.created", nameof(Category), category.Id, $"Category '{category.Name}' created.");
        await db.SaveChangesAsync(cancellationToken);

        return CategoryResponse.From(category);
    }

    public async Task<CategoryResponse> UpdateAsync(Guid actorId, Guid id, CategoryRequest request, CancellationToken cancellationToken = default)
    {
        var name = Validate(request);
        var category = await db.Categories.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken)
            ?? throw PosException.NotFound("Category not found.");

        category.Name = name;
        category.Description = request.Description?.Trim();
        category.IsActive = request.IsActive;
        category.UpdatedAt = DateTime.UtcNow;

        audit.Log(actorId, "category.updated", nameof(Category), category.Id, $"Category '{category.Name}' updated.");
        await db.SaveChangesAsync(cancellationToken);

        return CategoryResponse.From(category);
    }

    public async Task DeactivateAsync(Guid actorId, Guid id, CancellationToken cancellationToken = default)
    {
        var category = await db.Categories.SingleOrDefaultAsync(candidate => candidate.Id == id, cancellationToken)
            ?? throw PosException.NotFound("Category not found.");

        category.IsActive = false;
        category.UpdatedAt = DateTime.UtcNow;

        audit.Log(actorId, "category.deactivated", nameof(Category), category.Id, $"Category '{category.Name}' deactivated.");
        await db.SaveChangesAsync(cancellationToken);
    }

    private static string Validate(CategoryRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw PosException.Validation(new Dictionary<string, string[]>
            {
                ["name"] = ["Name is required."],
            });
        }

        return request.Name.Trim();
    }
}
