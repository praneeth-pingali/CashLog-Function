using CashLog_Function.Auth;
using CashLog_Function.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Extensions.Mcp;

namespace CashLog_Function.Functions.Mcp;

public sealed class StatsMcpFunctions(CashLogService service, EntraAuthService auth)
{
    [Function("GetCurrentUserMcp")]
    public Task<string> GetCurrentUser(
        [McpToolTrigger("get_current_user", "Get the signed-in Microsoft Entra ID user profile.")] ToolInvocationContext context,
        CancellationToken ct) =>
        McpHelpers.ExecuteAsync(context, auth, user => Task.FromResult<object>(user), ct);

    [Function("GetStatsMcp")]
    public Task<string> GetStats(
        [McpToolTrigger("get_stats", "Get net worth, income/expense totals, and category breakdowns.")] ToolInvocationContext context,
        [McpToolProperty("year", "Optional 4-digit year filter")] int? year,
        [McpToolProperty("month", "Optional month filter (1-12)")] int? month,
        CancellationToken ct) =>
        McpHelpers.ExecuteAsync(context, auth, async user =>
            await service.GetStatsAsync(user.UserId, year, month, ct), ct);
}
