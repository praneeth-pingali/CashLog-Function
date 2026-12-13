using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using CashLog_Function.Auth;
using CashLog_Function.Services;
using Microsoft.Azure.Functions.Worker.Http;

namespace CashLog_Function.Functions.Http;

internal static class HttpHelpers
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter() }
    };

    public static async Task<HttpResponseData> ExecuteAsync(
        HttpRequestData req,
        EntraAuthService auth,
        Func<UserContext, Task<HttpResponseData>> action,
        CancellationToken ct = default)
    {
        var user = await auth.AuthenticateAsync(req, ct);
        if (user is null)
            return await ErrorAsync(req, HttpStatusCode.Unauthorized, "Unauthorized. Sign in with Microsoft Entra ID.");

        try
        {
            return await action(user);
        }
        catch (ValidationException ex)
        {
            return await ErrorAsync(req, HttpStatusCode.BadRequest, ex.Message);
        }
        catch (NotFoundException ex)
        {
            return await ErrorAsync(req, HttpStatusCode.NotFound, ex.Message);
        }
        catch (ConflictException ex)
        {
            return await ErrorAsync(req, HttpStatusCode.Conflict, ex.Message);
        }
        catch (JsonException)
        {
            return await ErrorAsync(req, HttpStatusCode.BadRequest, "Invalid JSON request body.");
        }
    }

    public static async Task<T> ReadJsonAsync<T>(HttpRequestData req, CancellationToken ct = default)
    {
        var body = await JsonSerializer.DeserializeAsync<T>(req.Body, JsonOptions, ct);
        return body ?? throw new ValidationException("Request body is required.");
    }

    public static async Task<HttpResponseData> JsonAsync<T>(HttpRequestData req, HttpStatusCode status, T payload)
    {
        var res = req.CreateResponse(status);
        res.Headers.Add("Content-Type", "application/json; charset=utf-8");
        await res.WriteStringAsync(JsonSerializer.Serialize(payload, JsonOptions));
        return res;
    }

    public static Task<HttpResponseData> ErrorAsync(HttpRequestData req, HttpStatusCode status, string message) =>
        JsonAsync(req, status, new { error = message });

    public static string? GetQuery(HttpRequestData req, string key) =>
        req.Query[key];

    public static int? GetIntQuery(HttpRequestData req, string key)
    {
        var raw = req.Query[key];
        if (string.IsNullOrWhiteSpace(raw))
            return null;
        if (int.TryParse(raw, out var value))
            return value;
        throw new ValidationException($"Query parameter '{key}' must be an integer.");
    }

    public static bool GetBoolQuery(HttpRequestData req, string key, bool defaultValue = false)
    {
        var raw = req.Query[key];
        if (string.IsNullOrWhiteSpace(raw))
            return defaultValue;
        if (bool.TryParse(raw, out var value))
            return value;
        throw new ValidationException($"Query parameter '{key}' must be true or false.");
    }

    public static TEnum? GetEnumQuery<TEnum>(HttpRequestData req, string key) where TEnum : struct, Enum
    {
        var raw = req.Query[key];
        if (string.IsNullOrWhiteSpace(raw))
            return null;
        if (Enum.TryParse<TEnum>(raw.Trim(), ignoreCase: true, out var value))
            return value;
        throw new ValidationException($"Query parameter '{key}' has invalid value '{raw}'.");
    }
}
