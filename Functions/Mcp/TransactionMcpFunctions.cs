using CashLog_Function.Auth;
using CashLog_Function.Models;
using CashLog_Function.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Extensions.Mcp;

namespace CashLog_Function.Functions.Mcp;

public sealed class TransactionMcpFunctions(CashLogService service, EntraAuthService auth)
{
    [Function("ListTransactionsMcp")]
    public Task<string> ListTransactions(
        [McpToolTrigger("list_transactions", "List transactions newest first with optional filters.")] ToolInvocationContext context,
        [McpToolProperty("year", "Filter by 4-digit year")] int? year,
        [McpToolProperty("month", "Filter by month (1-12)")] int? month,
        [McpToolProperty("categoryId", "Filter by category ID")] string? categoryId,
        [McpToolProperty("categoryName", "Filter by category name")] string? categoryName,
        [McpToolProperty("accountId", "Filter by account ID")] string? accountId,
        [McpToolProperty("type", "Filter by Expense or Income")] string? type,
        [McpToolProperty("limit", "Maximum number of transactions to return")] int? limit,
        CancellationToken ct) =>
        McpHelpers.ExecuteAsync(context, auth, async user =>
        {
            var filter = new TransactionFilter(
                Year: year,
                Month: month,
                CategoryId: categoryId,
                CategoryName: categoryName,
                AccountId: accountId,
                Type: McpHelpers.ParseEnum<TransactionType>(type, "type"),
                Limit: limit);
            return await service.ListTransactionsAsync(user.UserId, filter, ct);
        }, ct);

    [Function("GetTransactionMcp")]
    public Task<string> GetTransaction(
        [McpToolTrigger("get_transaction", "Get a single transaction by ID.")] ToolInvocationContext context,
        [McpToolProperty("transactionId", "Transaction ID", true)] string transactionId,
        CancellationToken ct) =>
        McpHelpers.ExecuteAsync(context, auth, async user =>
            await service.GetTransactionAsync(user.UserId, transactionId, ct), ct);

    [Function("CreateTransactionMcp")]
    public Task<string> CreateTransaction(
        [McpToolTrigger("create_transaction", "Create an expense or income transaction and update the account balance.")] ToolInvocationContext context,
        [McpToolProperty("amount", "Positive transaction amount", true)] double amount,
        [McpToolProperty("type", "Expense or Income (defaults to Expense)")] string? type,
        [McpToolProperty("accountId", "Target account ID (or pass accountName)")] string? accountId,
        [McpToolProperty("accountName", "Target account name if accountId is omitted")] string? accountName,
        [McpToolProperty("categoryId", "Category ID (optional)")] string? categoryId,
        [McpToolProperty("categoryName", "Category name (optional)")] string? categoryName,
        [McpToolProperty("description", "Short transaction description")] string? description,
        [McpToolProperty("date", "Optional ISO-8601 UTC date")] string? date,
        CancellationToken ct) =>
        McpHelpers.ExecuteAsync(context, auth, async user =>
        {
            var req = new CreateTransactionRequest(
                Type: McpHelpers.ParseEnum<TransactionType>(type, "type"),
                AccountId: accountId,
                AccountName: accountName,
                CategoryId: categoryId,
                CategoryName: categoryName,
                Description: description,
                Amount: Convert.ToDecimal(amount),
                Date: McpHelpers.ParseUtcDate(date));
            return await service.CreateTransactionAsync(user.UserId, req, ct);
        }, ct);

    [Function("UpdateTransactionMcp")]
    public Task<string> UpdateTransaction(
        [McpToolTrigger("update_transaction", "Update a transaction and automatically adjust account balance(s).")] ToolInvocationContext context,
        [McpToolProperty("transactionId", "Transaction ID", true)] string transactionId,
        [McpToolProperty("amount", "Updated positive amount")] double? amount,
        [McpToolProperty("type", "Expense or Income")] string? type,
        [McpToolProperty("accountId", "Updated account ID")] string? accountId,
        [McpToolProperty("accountName", "Updated account name")] string? accountName,
        [McpToolProperty("categoryId", "Updated category ID")] string? categoryId,
        [McpToolProperty("categoryName", "Updated category name")] string? categoryName,
        [McpToolProperty("description", "Updated description")] string? description,
        [McpToolProperty("date", "Updated ISO-8601 UTC date")] string? date,
        CancellationToken ct) =>
        McpHelpers.ExecuteAsync(context, auth, async user =>
        {
            var req = new UpdateTransactionRequest(
                Type: McpHelpers.ParseEnum<TransactionType>(type, "type"),
                AccountId: accountId,
                AccountName: accountName,
                CategoryId: categoryId,
                CategoryName: categoryName,
                Description: description,
                Amount: amount.HasValue ? Convert.ToDecimal(amount.Value) : null,
                Date: McpHelpers.ParseUtcDate(date));
            return await service.UpdateTransactionAsync(user.UserId, transactionId, req, ct);
        }, ct);

    [Function("DeleteTransactionMcp")]
    public Task<string> DeleteTransaction(
        [McpToolTrigger("delete_transaction", "Delete a transaction and reverse its balance effect on the account.")] ToolInvocationContext context,
        [McpToolProperty("transactionId", "Transaction ID", true)] string transactionId,
        CancellationToken ct) =>
        McpHelpers.ExecuteAsync(context, auth, async user =>
        {
            await service.DeleteTransactionAsync(user.UserId, transactionId, ct);
            return new { deleted = true, transactionId };
        }, ct);
}
