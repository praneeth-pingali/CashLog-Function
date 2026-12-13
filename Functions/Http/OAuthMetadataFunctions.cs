using System.Net;
using System.Net.Http.Headers;
using System.Web;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Configuration;

namespace CashLog_Function.Functions.Http;

/// <summary>
/// Serves OAuth 2.0 discovery metadata and thin Entra ID authorize/token wrappers
/// that strip RFC 8707 'resource' parameters rejected by Entra ID v2.0 (AADSTS901002).
/// </summary>
public sealed class OAuthMetadataFunctions(IConfiguration config)
{
    private static readonly HttpClient HttpClient = new();

    [Function("OAuthProtectedResourceMetadata")]
    public Task<HttpResponseData> GetProtectedResourceMetadata(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = ".well-known/oauth-protected-resource")] HttpRequestData req) =>
        BuildProtectedResourceResponse(req);

    [Function("OAuthMcpProtectedResourceMetadata")]
    public Task<HttpResponseData> GetMcpProtectedResourceMetadata(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = ".well-known/oauth-protected-resource/runtime/webhooks/mcp")] HttpRequestData req) =>
        BuildProtectedResourceResponse(req);

    [Function("OAuthAuthorizationServerMetadata")]
    public Task<HttpResponseData> GetAuthorizationServerMetadata(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = ".well-known/oauth-authorization-server")] HttpRequestData req)
    {
        var (tenantId, clientId) = GetEntraConfig();
        if (string.IsNullOrWhiteSpace(tenantId) || string.IsNullOrWhiteSpace(clientId))
        {
            return HttpHelpers.ErrorAsync(
                req,
                HttpStatusCode.InternalServerError,
                "EntraId:TenantId and EntraId:ClientId must be configured.");
        }

        var baseUrl = ResolveBaseUrl(req);
        var payload = new
        {
            issuer = baseUrl,
            authorization_endpoint = $"{baseUrl}/oauth/authorize",
            token_endpoint = $"{baseUrl}/oauth/token",
            jwks_uri = $"https://login.microsoftonline.com/{tenantId}/discovery/v2.0/keys",
            response_types_supported = new[] { "code" },
            grant_types_supported = new[] { "authorization_code", "refresh_token" },
            code_challenge_methods_supported = new[] { "S256" },
            token_endpoint_auth_methods_supported = new[] { "client_secret_post", "client_secret_basic", "none" },
            scopes_supported = BuildScopes(clientId)
        };

        return HttpHelpers.JsonAsync(req, HttpStatusCode.OK, payload);
    }

    [Function("OAuthAuthorizeProxy")]
    public Task<HttpResponseData> AuthorizeProxy(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "oauth/authorize")] HttpRequestData req)
    {
        var (tenantId, clientId) = GetEntraConfig();
        if (string.IsNullOrWhiteSpace(tenantId) || string.IsNullOrWhiteSpace(clientId))
        {
            return HttpHelpers.ErrorAsync(
                req,
                HttpStatusCode.InternalServerError,
                "EntraId:TenantId and EntraId:ClientId must be configured.");
        }

        var query = HttpUtility.ParseQueryString(req.Url.Query);
        query.Remove("resource");

        var apiScope = $"api://{clientId}/user_impersonation";
        var currentScope = query["scope"] ?? string.Empty;
        if (!currentScope.Contains($"api://{clientId}/", StringComparison.OrdinalIgnoreCase))
        {
            query["scope"] = string.IsNullOrWhiteSpace(currentScope)
                ? string.Join(" ", BuildScopes(clientId))
                : $"{apiScope} {currentScope}";
        }

        var pairs = new List<string>();
        foreach (string? key in query.AllKeys)
        {
            if (string.IsNullOrEmpty(key))
                continue;
            var val = query[key] ?? string.Empty;
            pairs.Add($"{Uri.EscapeDataString(key)}={Uri.EscapeDataString(val)}");
        }

        var target = $"https://login.microsoftonline.com/{tenantId}/oauth2/v2.0/authorize?{string.Join("&", pairs)}";
        var res = req.CreateResponse(HttpStatusCode.Redirect);
        res.Headers.Add("Location", target);
        return Task.FromResult(res);
    }

    [Function("OAuthTokenProxy")]
    public async Task<HttpResponseData> TokenProxy(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "oauth/token")] HttpRequestData req,
        CancellationToken ct)
    {
        var (tenantId, _) = GetEntraConfig();
        if (string.IsNullOrWhiteSpace(tenantId))
        {
            return await HttpHelpers.ErrorAsync(
                req,
                HttpStatusCode.InternalServerError,
                "EntraId:TenantId must be configured.");
        }

        var rawBody = await new StreamReader(req.Body).ReadToEndAsync(ct);
        var parsed = HttpUtility.ParseQueryString(rawBody);
        parsed.Remove("resource");

        var formFields = new List<KeyValuePair<string, string>>();
        foreach (string? key in parsed.AllKeys)
        {
            if (string.IsNullOrEmpty(key))
                continue;
            formFields.Add(new KeyValuePair<string, string>(key, parsed[key] ?? string.Empty));
        }

        using var forward = new HttpRequestMessage(
            HttpMethod.Post,
            $"https://login.microsoftonline.com/{tenantId}/oauth2/v2.0/token")
        {
            Content = new FormUrlEncodedContent(formFields)
        };

        if (req.Headers.TryGetValues("Authorization", out var authHeaders))
        {
            var authVal = authHeaders.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(authVal) &&
                AuthenticationHeaderValue.TryParse(authVal, out var headerValue))
            {
                forward.Headers.Authorization = headerValue;
            }
        }

        using var entraRes = await HttpClient.SendAsync(forward, ct);
        var responseText = await entraRes.Content.ReadAsStringAsync(ct);

        var res = req.CreateResponse(entraRes.StatusCode);
        res.Headers.Add("Content-Type", "application/json; charset=utf-8");
        await res.WriteStringAsync(responseText, ct);
        return res;
    }

    private Task<HttpResponseData> BuildProtectedResourceResponse(HttpRequestData req)
    {
        var (tenantId, clientId) = GetEntraConfig();
        if (string.IsNullOrWhiteSpace(tenantId) || string.IsNullOrWhiteSpace(clientId))
        {
            return HttpHelpers.ErrorAsync(
                req,
                HttpStatusCode.InternalServerError,
                "EntraId:TenantId and EntraId:ClientId must be configured.");
        }

        var baseUrl = ResolveBaseUrl(req);
        var payload = new
        {
            resource = $"{baseUrl}/runtime/webhooks/mcp",
            authorization_servers = new[] { baseUrl },
            scopes_supported = BuildScopes(clientId),
            bearer_methods_supported = new[] { "header" }
        };

        return HttpHelpers.JsonAsync(req, HttpStatusCode.OK, payload);
    }

    private (string? TenantId, string? ClientId) GetEntraConfig()
    {
        var tenantId = FirstNonEmpty(
            config["EntraId:TenantId"],
            config["EntraId__TenantId"],
            config["AzureAd:TenantId"],
            config["AzureAd__TenantId"]);

        var clientId = FirstNonEmpty(
            config["EntraId:ClientId"],
            config["EntraId__ClientId"],
            config["AzureAd:ClientId"],
            config["AzureAd__ClientId"],
            config["WEBSITE_AUTH_CLIENT_ID"]);

        return (tenantId, clientId);
    }

    private string ResolveBaseUrl(HttpRequestData req)
    {
        var configured = FirstNonEmpty(config["PublicBaseUrl"]);
        if (!string.IsNullOrWhiteSpace(configured))
            return configured.TrimEnd('/');

        var scheme = req.Headers.TryGetValues("X-Forwarded-Proto", out var protoValues)
            ? protoValues.FirstOrDefault()
            : null;
        var host = req.Headers.TryGetValues("X-Forwarded-Host", out var hostValues)
            ? hostValues.FirstOrDefault()
            : null;

        if (!string.IsNullOrWhiteSpace(scheme) && !string.IsNullOrWhiteSpace(host))
            return $"{scheme}://{host}".TrimEnd('/');

        return req.Url.GetLeftPart(UriPartial.Authority).TrimEnd('/');
    }

    private static string[] BuildScopes(string clientId) =>
    [
        $"api://{clientId}/user_impersonation",
        "openid",
        "profile",
        "email",
        "offline_access"
    ];

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
}
