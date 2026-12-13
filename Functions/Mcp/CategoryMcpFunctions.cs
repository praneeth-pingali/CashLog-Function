using CashLog_Function.Auth;
using CashLog_Function.Models;
using CashLog_Function.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Extensions.Mcp;

namespace CashLog_Function.Functions.Mcp;

public sealed class CategoryMcpFunctions(CashLogService service, EntraAuthService auth)
{
    [Function("ListCategoriesMcp")]
    public Task<string> ListCategories(
        [McpToolTrigger("list_categories", "List all categories for the signed-in user.")] ToolInvocationContext context,
        CancellationToken ct) =>
        McpHelpers.ExecuteAsync(context, auth, async user =>
            await service.ListCategoriesAsync(user.UserId, ct), ct);

    [Function("GetCategoryMcp")]
    public Task<string> GetCategory(
        [McpToolTrigger("get_category", "Get a single category by ID.")] ToolInvocationContext context,
        [McpToolProperty("categoryId", "Category ID", true)] string categoryId,
        CancellationToken ct) =>
        McpHelpers.ExecuteAsync(context, auth, async user =>
            await service.GetCategoryAsync(user.UserId, categoryId, ct), ct);

    [Function("CreateCategoryMcp")]
    public Task<string> CreateCategory(
        [McpToolTrigger("create_category", "Create a new transaction category.")] ToolInvocationContext context,
        [McpToolProperty("name", "Category name", true)] string name,
        CancellationToken ct) =>
        McpHelpers.ExecuteAsync(context, auth, async user =>
            await service.CreateCategoryAsync(user.UserId, new CreateCategoryRequest(name), ct), ct);

    [Function("UpdateCategoryMcp")]
    public Task<string> UpdateCategory(
        [McpToolTrigger("update_category", "Rename an existing category.")] ToolInvocationContext context,
        [McpToolProperty("categoryId", "Category ID", true)] string categoryId,
        [McpToolProperty("name", "New category name", true)] string name,
        CancellationToken ct) =>
        McpHelpers.ExecuteAsync(context, auth, async user =>
            await service.UpdateCategoryAsync(user.UserId, categoryId, new UpdateCategoryRequest(name), ct), ct);

    [Function("DeleteCategoryMcp")]
    public Task<string> DeleteCategory(
        [McpToolTrigger("delete_category", "Delete a category by ID.")] ToolInvocationContext context,
        [McpToolProperty("categoryId", "Category ID", true)] string categoryId,
        [McpToolProperty("force", "Delete even if transactions reference this category")] bool? force,
        CancellationToken ct) =>
        McpHelpers.ExecuteAsync(context, auth, async user =>
        {
            await service.DeleteCategoryAsync(user.UserId, categoryId, force ?? false, ct);
            return new { deleted = true, categoryId };
        }, ct);
}
