using Microsoft.EntityFrameworkCore;
using SpeedLearn.Contracts;
using SpeedLearn.Data;
using SpeedLearn.Models;

namespace SpeedLearn.Endpoints;

public static class ProductEndpoints
{
    public static IEndpointRouteBuilder MapProductEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/products")
            .WithTags("Products")
            .RequireAuthorization();

        group.MapGet("/", GetAllAsync)
            .WithName("ListProducts")
            .WithSummary("List all products")
            .Produces<List<ProductResponse>>();

        group.MapGet("/{id:int}", GetByIdAsync)
            .WithName("GetProduct")
            .WithSummary("Get a product by id")
            .Produces<ProductResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPost("/", CreateAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.Admin))
            .WithName("CreateProduct")
            .WithSummary("Create a product (admin only)")
            .Produces<ProductResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden);

        group.MapPut("/{id:int}", UpdateAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.Admin))
            .WithName("UpdateProduct")
            .WithSummary("Update a product (admin only)")
            .Produces<ProductResponse>()
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/{id:int}", DeleteAsync)
            .RequireAuthorization(policy => policy.RequireRole(Roles.Admin))
            .WithName("DeleteProduct")
            .WithSummary("Delete a product (admin only)")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static async Task<IResult> GetAllAsync(AppDbContext db) =>
        Results.Ok(await db.Products
            .AsNoTracking()
            .OrderBy(product => product.Id)
            .Select(product => new ProductResponse(
                product.Id,
                product.Name,
                product.Description,
                product.Price,
                product.Stock,
                product.CreatedAt,
                product.UpdatedAt))
            .ToListAsync());

    private static async Task<IResult> GetByIdAsync(int id, AppDbContext db)
    {
        var product = await db.Products.AsNoTracking().SingleOrDefaultAsync(candidate => candidate.Id == id);

        return product is null ? Results.NotFound() : Results.Ok(ProductResponse.From(product));
    }

    private static async Task<IResult> CreateAsync(ProductRequest request, AppDbContext db)
    {
        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var now = DateTime.UtcNow;
        var product = new Product
        {
            Name = request.Name!.Trim(),
            Description = request.Description?.Trim(),
            Price = request.Price,
            Stock = request.Stock,
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.Products.Add(product);
        await db.SaveChangesAsync();

        return Results.Created($"/api/products/{product.Id}", ProductResponse.From(product));
    }

    private static async Task<IResult> UpdateAsync(int id, ProductRequest request, AppDbContext db)
    {
        var errors = Validate(request);
        if (errors.Count > 0)
        {
            return Results.ValidationProblem(errors);
        }

        var product = await db.Products.SingleOrDefaultAsync(candidate => candidate.Id == id);
        if (product is null)
        {
            return Results.NotFound();
        }

        product.Name = request.Name!.Trim();
        product.Description = request.Description?.Trim();
        product.Price = request.Price;
        product.Stock = request.Stock;
        product.UpdatedAt = DateTime.UtcNow;

        await db.SaveChangesAsync();

        return Results.Ok(ProductResponse.From(product));
    }

    private static async Task<IResult> DeleteAsync(int id, AppDbContext db)
    {
        var product = await db.Products.SingleOrDefaultAsync(candidate => candidate.Id == id);
        if (product is null)
        {
            return Results.NotFound();
        }

        db.Products.Remove(product);
        await db.SaveChangesAsync();

        return Results.NoContent();
    }

    private static Dictionary<string, string[]> Validate(ProductRequest request)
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

        if (request.Stock < 0)
        {
            errors["stock"] = ["Stock cannot be negative."];
        }

        return errors;
    }
}
