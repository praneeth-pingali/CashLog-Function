using System.Globalization;
using System.Text.Json;
using CashLog_Function.Auth;
using CashLog_Function.Functions.Http;
using CashLog_Function.Services;
using Microsoft.Azure.Functions.Worker.Extensions.Mcp;

namespace CashLog_Function.Functions.Mcp;

internal static class McpHelpers
{
    public static async Task<string> ExecuteAsync(
        ToolInvocationContext context,
        EntraAuthService auth,
        Func<UserContext, Task<object>> action,
        CancellationToken ct = default)
    {
        var user = await auth.AuthenticateAsync(context, ct);
        if (user is null)
            return JsonSerializer.Serialize(new { ok = false, error = "Unauthorized. Sign in with Microsoft Entra ID." }, HttpHelpers.JsonOptions);

        try
        {
            var result = await action(user);
            return JsonSerializer.Serialize(new { ok = true, data = result }, HttpHelpers.JsonOptions);
        }
        catch (ServiceException ex)
        {
            return JsonSerializer.Serialize(new { ok = false, error = ex.Message }, HttpHelpers.JsonOptions);
        }
    }

    public static TEnum? ParseEnum<TEnum>(string? value, string fieldName) where TEnum : struct, Enum
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        if (Enum.TryParse<TEnum>(value.Trim(), ignoreCase: true, out var parsed))
            return parsed;
        throw new ValidationException($"Invalid value '{value}' for '{fieldName}'.");
    }

    public static DateTime? ParseUtcDate(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;
        if (DateTime.TryParse(value.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var parsed))
            return parsed;
        throw new ValidationException($"Invalid ISO-8601 date '{value}'.");
    }
}
