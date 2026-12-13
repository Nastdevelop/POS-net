using Pos.Domain.Entities;

namespace Pos.Application.Contracts;

public record CategoryRequest(string? Name, string? Description, bool IsActive = true);

public record CategoryResponse(
    Guid Id,
    string Name,
    string? Description,
    bool IsActive,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static CategoryResponse From(Category category) => new(
        category.Id,
        category.Name,
        category.Description,
        category.IsActive,
        category.CreatedAt,
        category.UpdatedAt);
}

public record MenuRequest(
    Guid CategoryId,
    string? Name,
    string? Description,
    decimal Price,
    string? ImageUrl,
    bool IsAvailable = true);

public record MenuResponse(
    Guid Id,
    Guid CategoryId,
    string CategoryName,
    string Name,
    string? Description,
    decimal Price,
    string? ImageUrl,
    bool IsAvailable,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static MenuResponse From(Menu menu) => new(
        menu.Id,
        menu.CategoryId,
        menu.Category?.Name ?? string.Empty,
        menu.Name,
        menu.Description,
        menu.Price,
        menu.ImageUrl,
        menu.IsAvailable,
        menu.CreatedAt,
        menu.UpdatedAt);
}

public record TableRequest(string? TableNumber, bool IsActive = true);

public record TableResponse(
    Guid Id,
    string TableNumber,
    string QrToken,
    bool IsActive,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static TableResponse From(DiningTable table) => new(
        table.Id,
        table.TableNumber,
        table.QrToken,
        table.IsActive,
        table.CreatedAt,
        table.UpdatedAt);
}

public record PublicTableResponse(Guid TableId, string TableNumber);

public record CashierRequest(string? Name, string? Email, string? Password, bool IsActive = true);

public record CashierResponse(
    Guid Id,
    string Name,
    string Email,
    bool IsActive,
    DateTime CreatedAt,
    DateTime UpdatedAt)
{
    public static CashierResponse From(User user) => new(
        user.Id,
        user.Name,
        user.Email,
        user.IsActive,
        user.CreatedAt,
        user.UpdatedAt);
}
