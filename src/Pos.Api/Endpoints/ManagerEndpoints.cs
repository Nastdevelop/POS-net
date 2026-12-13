using System.Security.Claims;
using Pos.Application.Contracts;
using Pos.Application.Services;
using Pos.Domain.Enums;

namespace Pos.Api.Endpoints;

public static class ManagerEndpoints
{
    public static IEndpointRouteBuilder MapManagerEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/manager")
            .WithTags("Manager")
            .RequireAuthorization(policy => policy.RequireRole("Manager"));

        MapCategories(group);
        MapMenus(group);
        MapTables(group);
        MapCashiers(group);
        MapReports(group);
        MapOrders(group);
        MapAuditLogs(group);

        return app;
    }

    private static void MapCategories(RouteGroupBuilder group)
    {
        group.MapGet("/categories", async (bool? includeInactive, CategoryService categories, CancellationToken cancellationToken) =>
                Results.Ok(await categories.ListAsync(includeInactive ?? false, cancellationToken)))
            .WithName("ListCategories");

        group.MapPost("/categories", async (
                ClaimsPrincipal principal,
                CategoryRequest request,
                CategoryService categories,
                CancellationToken cancellationToken) =>
            {
                var created = await categories.CreateAsync(principal.GetUserId(), request, cancellationToken);
                return Results.Created($"/api/v1/manager/categories/{created.Id}", created);
            })
            .WithName("CreateCategory");

        group.MapPut("/categories/{id:guid}", async (
                Guid id,
                ClaimsPrincipal principal,
                CategoryRequest request,
                CategoryService categories,
                CancellationToken cancellationToken) =>
                Results.Ok(await categories.UpdateAsync(principal.GetUserId(), id, request, cancellationToken)))
            .WithName("UpdateCategory");

        group.MapDelete("/categories/{id:guid}", async (
                Guid id,
                ClaimsPrincipal principal,
                CategoryService categories,
                CancellationToken cancellationToken) =>
            {
                await categories.DeactivateAsync(principal.GetUserId(), id, cancellationToken);
                return Results.NoContent();
            })
            .WithName("DeactivateCategory")
            .WithSummary("Soft-delete a category by marking it inactive.");
    }

    private static void MapMenus(RouteGroupBuilder group)
    {
        group.MapGet("/menus", async (bool? includeUnavailable, MenuService menus, CancellationToken cancellationToken) =>
                Results.Ok(await menus.ListAsync(includeUnavailable ?? true, cancellationToken)))
            .WithName("ListMenus");

        group.MapPost("/menus", async (
                ClaimsPrincipal principal,
                MenuRequest request,
                MenuService menus,
                CancellationToken cancellationToken) =>
            {
                var created = await menus.CreateAsync(principal.GetUserId(), request, cancellationToken);
                return Results.Created($"/api/v1/manager/menus/{created.Id}", created);
            })
            .WithName("CreateMenu");

        group.MapPut("/menus/{id:guid}", async (
                Guid id,
                ClaimsPrincipal principal,
                MenuRequest request,
                MenuService menus,
                CancellationToken cancellationToken) =>
                Results.Ok(await menus.UpdateAsync(principal.GetUserId(), id, request, cancellationToken)))
            .WithName("UpdateMenu");

        group.MapDelete("/menus/{id:guid}", async (
                Guid id,
                ClaimsPrincipal principal,
                MenuService menus,
                CancellationToken cancellationToken) =>
            {
                await menus.DeactivateAsync(principal.GetUserId(), id, cancellationToken);
                return Results.NoContent();
            })
            .WithName("DeactivateMenu")
            .WithSummary("Soft-delete a menu by marking it unavailable.");
    }

    private static void MapTables(RouteGroupBuilder group)
    {
        group.MapGet("/tables", async (bool? includeInactive, TableService tables, CancellationToken cancellationToken) =>
                Results.Ok(await tables.ListAsync(includeInactive ?? false, cancellationToken)))
            .WithName("ListTables");

        group.MapPost("/tables", async (
                ClaimsPrincipal principal,
                TableRequest request,
                TableService tables,
                CancellationToken cancellationToken) =>
            {
                var created = await tables.CreateAsync(principal.GetUserId(), request, cancellationToken);
                return Results.Created($"/api/v1/manager/tables/{created.Id}", created);
            })
            .WithName("CreateTable");

        group.MapPut("/tables/{id:guid}", async (
                Guid id,
                ClaimsPrincipal principal,
                TableRequest request,
                TableService tables,
                CancellationToken cancellationToken) =>
                Results.Ok(await tables.UpdateAsync(principal.GetUserId(), id, request, cancellationToken)))
            .WithName("UpdateTable");

        group.MapPost("/tables/{id:guid}/regenerate-qr", async (
                Guid id,
                ClaimsPrincipal principal,
                TableService tables,
                CancellationToken cancellationToken) =>
                Results.Ok(await tables.RegenerateQrAsync(principal.GetUserId(), id, cancellationToken)))
            .WithName("RegenerateTableQr");

        group.MapDelete("/tables/{id:guid}", async (
                Guid id,
                ClaimsPrincipal principal,
                TableService tables,
                CancellationToken cancellationToken) =>
            {
                await tables.DeactivateAsync(principal.GetUserId(), id, cancellationToken);
                return Results.NoContent();
            })
            .WithName("DeactivateTable");
    }

    private static void MapCashiers(RouteGroupBuilder group)
    {
        group.MapGet("/cashiers", async (CashierService cashiers, CancellationToken cancellationToken) =>
                Results.Ok(await cashiers.ListAsync(cancellationToken)))
            .WithName("ListCashiers");

        group.MapPost("/cashiers", async (
                ClaimsPrincipal principal,
                CashierRequest request,
                CashierService cashiers,
                CancellationToken cancellationToken) =>
            {
                var created = await cashiers.CreateAsync(principal.GetUserId(), request, cancellationToken);
                return Results.Created($"/api/v1/manager/cashiers/{created.Id}", created);
            })
            .WithName("CreateCashier");

        group.MapPut("/cashiers/{id:guid}", async (
                Guid id,
                ClaimsPrincipal principal,
                CashierRequest request,
                CashierService cashiers,
                CancellationToken cancellationToken) =>
                Results.Ok(await cashiers.UpdateAsync(principal.GetUserId(), id, request, cancellationToken)))
            .WithName("UpdateCashier");
    }

    private static void MapReports(RouteGroupBuilder group)
    {
        group.MapGet("/reports/sales", async (DateTime? from, DateTime? to, ReportService reports, CancellationToken cancellationToken) =>
                Results.Ok(await reports.SalesAsync(from, to, cancellationToken)))
            .WithName("SalesReport");

        group.MapGet("/reports/cash", async (DateTime? from, DateTime? to, ReportService reports, CancellationToken cancellationToken) =>
                Results.Ok(await reports.CashAsync(from, to, cancellationToken)))
            .WithName("CashReport");
    }

    private static void MapOrders(RouteGroupBuilder group)
    {
        group.MapGet("/orders", async (
                OrderStatus? status,
                int page,
                int pageSize,
                OrderService orders,
                CancellationToken cancellationToken) =>
            {
                page = page == 0 ? 1 : page;
                pageSize = pageSize == 0 ? 20 : pageSize;
                return Results.Ok(await orders.ListAsync(status, page, pageSize, cancellationToken));
            })
            .WithName("ListManagerOrders");

        group.MapGet("/orders/{orderId:guid}", async (
                Guid orderId,
                OrderService orders,
                CancellationToken cancellationToken) =>
                Results.Ok(await orders.GetAsync(orderId, cancellationToken)))
            .WithName("GetManagerOrder");
    }

    private static void MapAuditLogs(RouteGroupBuilder group)
    {
        group.MapGet("/audit-logs", async (
                string? action,
                DateTime? from,
                DateTime? to,
                int page,
                int pageSize,
                AuditQueryService auditLogs,
                CancellationToken cancellationToken) =>
            {
                page = page == 0 ? 1 : page;
                pageSize = pageSize == 0 ? 20 : pageSize;
                return Results.Ok(await auditLogs.ListAsync(action, from, to, page, pageSize, cancellationToken));
            })
            .WithName("ListAuditLogs");
    }
}
