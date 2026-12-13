using CashLog_Function.Auth;
using CashLog_Function.Models;
using CashLog_Function.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Extensions.Mcp;

namespace CashLog_Function.Functions.Mcp;

public sealed class AccountMcpFunctions(CashLogService service, EntraAuthService auth)
{
    [Function("ListAccountsMcp")]
    public Task<string> ListAccounts(
        [McpToolTrigger("list_accounts", "List all financial accounts for the signed-in user.")] ToolInvocationContext context,
        CancellationToken ct) =>
        McpHelpers.ExecuteAsync(context, auth, async user =>
            await service.ListAccountsAsync(user.UserId, ct), ct);

    [Function("GetAccountMcp")]
    public Task<string> GetAccount(
        [McpToolTrigger("get_account", "Get a single financial account by ID.")] ToolInvocationContext context,
        [McpToolProperty("accountId", "Account ID", true)] string accountId,
        CancellationToken ct) =>
        McpHelpers.ExecuteAsync(context, auth, async user =>
            await service.GetAccountAsync(user.UserId, accountId, ct), ct);

    [Function("CreateAccountMcp")]
    public Task<string> CreateAccount(
        [McpToolTrigger("create_account", "Create a new Debit or Credit account.")] ToolInvocationContext context,
        [McpToolProperty("name", "Account name", true)] string name,
        [McpToolProperty("accountType", "Debit or Credit (defaults to Debit)")] string? accountType,
        [McpToolProperty("balance", "Initial balance (defaults to 0)")] double? balance,
        CancellationToken ct) =>
        McpHelpers.ExecuteAsync(context, auth, async user =>
        {
            var req = new CreateAccountRequest(
                Name: name,
                AccountType: McpHelpers.ParseEnum<AccountType>(accountType, "accountType"),
                Balance: balance.HasValue ? Convert.ToDecimal(balance.Value) : null);
            return await service.CreateAccountAsync(user.UserId, req, ct);
        }, ct);

    [Function("UpdateAccountMcp")]
    public Task<string> UpdateAccount(
        [McpToolTrigger("update_account", "Update an account's name, type, or balance.")] ToolInvocationContext context,
        [McpToolProperty("accountId", "Account ID", true)] string accountId,
        [McpToolProperty("name", "New account name")] string? name,
        [McpToolProperty("accountType", "Debit or Credit")] string? accountType,
        [McpToolProperty("balance", "Replacement balance")] double? balance,
        CancellationToken ct) =>
        McpHelpers.ExecuteAsync(context, auth, async user =>
        {
            var req = new UpdateAccountRequest(
                Name: name,
                AccountType: McpHelpers.ParseEnum<AccountType>(accountType, "accountType"),
                Balance: balance.HasValue ? Convert.ToDecimal(balance.Value) : null);
            return await service.UpdateAccountAsync(user.UserId, accountId, req, ct);
        }, ct);

    [Function("DeleteAccountMcp")]
    public Task<string> DeleteAccount(
        [McpToolTrigger("delete_account", "Delete an account by ID.")] ToolInvocationContext context,
        [McpToolProperty("accountId", "Account ID", true)] string accountId,
        [McpToolProperty("force", "Delete even if transactions reference this account")] bool? force,
        CancellationToken ct) =>
        McpHelpers.ExecuteAsync(context, auth, async user =>
        {
            await service.DeleteAccountAsync(user.UserId, accountId, force ?? false, ct);
            return new { deleted = true, accountId };
        }, ct);

    [Function("TransferAccountsMcp")]
    public Task<string> Transfer(
        [McpToolTrigger("transfer_between_accounts", "Transfer money from one account to another.")] ToolInvocationContext context,
        [McpToolProperty("fromAccountId", "Source account ID", true)] string fromAccountId,
        [McpToolProperty("toAccountId", "Destination account ID", true)] string toAccountId,
        [McpToolProperty("amount", "Positive amount to transfer", true)] double amount,
        CancellationToken ct) =>
        McpHelpers.ExecuteAsync(context, auth, async user =>
        {
            var req = new TransferRequest(fromAccountId, toAccountId, Convert.ToDecimal(amount));
            return await service.TransferAsync(user.UserId, req, ct);
        }, ct);
}
