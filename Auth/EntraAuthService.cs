using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Extensions.Mcp;
using Microsoft.Azure.Functions.Worker.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace CashLog_Function.Auth;

/// <summary>
/// Resolves and validates the signed-in Microsoft Entra ID user for both HTTP and MCP invocations.
/// Supports Azure App Service / Functions Easy Auth headers and Entra ID Bearer JWT tokens.
/// </summary>
public sealed class EntraAuthService
{
    private const string ObjectIdClaimUri = "http://schemas.microsoft.com/identity/claims/objectidentifier";

    private readonly string? _tenantId;
    private readonly string[] _validAudiences;
    private readonly bool _easyAuthEnabled;
    private readonly ILogger<EntraAuthService> _logger;
    private readonly JwtSecurityTokenHandler _tokenHandler = new() { MapInboundClaims = false };
    private readonly ConfigurationManager<OpenIdConnectConfiguration>? _oidcConfigManager;

    public EntraAuthService(IConfiguration config, ILogger<EntraAuthService> logger)
    {
        _logger = logger;

        _tenantId = FirstNonEmpty(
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

        var audience = FirstNonEmpty(
            config["EntraId:Audience"],
            config["EntraId__Audience"],
            config["AzureAd:Audience"],
            config["AzureAd__Audience"]);

        var audiences = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!string.IsNullOrWhiteSpace(audience))
            audiences.Add(audience.Trim());
        if (!string.IsNullOrWhiteSpace(clientId))
        {
            var trimmed = clientId.Trim();
            audiences.Add(trimmed);
            audiences.Add($"api://{trimmed}");
        }
        _validAudiences = audiences.ToArray();

        _easyAuthEnabled = string.Equals(
            config["WEBSITE_AUTH_ENABLED"],
            "True",
            StringComparison.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(_tenantId))
        {
            var metadataAddress = $"https://login.microsoftonline.com/{_tenantId.Trim()}/v2.0/.well-known/openid-configuration";
            _oidcConfigManager = new ConfigurationManager<OpenIdConnectConfiguration>(
                metadataAddress,
                new OpenIdConnectConfigurationRetriever());
        }
    }

    public async Task<UserContext?> AuthenticateAsync(
        Microsoft.Azure.Functions.Worker.Http.HttpRequestData req,
        CancellationToken ct = default)
    {
        var httpUser = req.FunctionContext.GetHttpContext()?.User;
        if (httpUser?.Identity?.IsAuthenticated == true)
        {
            var fromPrincipal = FromClaimsPrincipal(httpUser);
            if (fromPrincipal is not null)
                return fromPrincipal;
        }

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in req.Headers)
        {
            var value = header.Value.FirstOrDefault();
            if (!string.IsNullOrEmpty(value))
                headers[header.Key] = value;
        }

        return await AuthenticateHeadersAsync(headers, ct);
    }

    public async Task<UserContext?> AuthenticateAsync(ToolInvocationContext context, CancellationToken ct = default)
    {
        if (!context.TryGetHttpTransport(out var httpTransport) || httpTransport?.Headers is null)
            return null;

        var headers = new Dictionary<string, string>(httpTransport.Headers, StringComparer.OrdinalIgnoreCase);
        return await AuthenticateHeadersAsync(headers, ct);
    }

    private async Task<UserContext?> AuthenticateHeadersAsync(
        IReadOnlyDictionary<string, string> headers,
        CancellationToken ct)
    {
        if (headers.TryGetValue("Authorization", out var authHeader) &&
            authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            var token = authHeader["Bearer ".Length..].Trim();
            if (!string.IsNullOrEmpty(token))
            {
                var user = await ValidateBearerTokenAsync(token, ct);
                if (user is not null)
                    return user;
            }
        }

        if (_easyAuthEnabled)
            return FromEasyAuthHeaders(headers);

        return null;
    }

    private async Task<UserContext?> ValidateBearerTokenAsync(string token, CancellationToken ct)
    {
        if (_oidcConfigManager is null || _validAudiences.Length == 0)
        {
            _logger.LogWarning("Bearer token received, but EntraId:TenantId and EntraId:ClientId/Audience are not configured.");
            return null;
        }

        try
        {
            var oidcConfig = await _oidcConfigManager.GetConfigurationAsync(ct);
            var validationParameters = new TokenValidationParameters
            {
                ValidateIssuerSigningKey = true,
                IssuerSigningKeys = oidcConfig.SigningKeys,
                ValidateAudience = true,
                ValidAudiences = _validAudiences,
                ValidateLifetime = true,
                ValidateIssuer = true,
                IssuerValidator = ValidateEntraIssuer
            };

            var principal = _tokenHandler.ValidateToken(token, validationParameters, out _);
            return FromClaimsPrincipal(principal);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Entra ID JWT validation failed.");
            return null;
        }
    }

    private string ValidateEntraIssuer(string issuer, SecurityToken securityToken, TokenValidationParameters parameters)
    {
        var tenant = _tenantId!.Trim();
        var isMultiTenant = tenant.Equals("common", StringComparison.OrdinalIgnoreCase)
                            || tenant.Equals("organizations", StringComparison.OrdinalIgnoreCase)
                            || tenant.Equals("consumers", StringComparison.OrdinalIgnoreCase);

        if (isMultiTenant)
        {
            if (issuer.StartsWith("https://login.microsoftonline.com/", StringComparison.OrdinalIgnoreCase)
                || issuer.StartsWith("https://sts.windows.net/", StringComparison.OrdinalIgnoreCase))
                return issuer;
        }
        else
        {
            var v2 = $"https://login.microsoftonline.com/{tenant}/v2.0";
            var v1 = $"https://sts.windows.net/{tenant}/";
            if (issuer.Equals(v2, StringComparison.OrdinalIgnoreCase)
                || issuer.Equals(v1, StringComparison.OrdinalIgnoreCase))
                return issuer;
        }

        throw new SecurityTokenInvalidIssuerException($"Untrusted Entra ID issuer: {issuer}");
    }

    private static UserContext? FromClaimsPrincipal(ClaimsPrincipal principal)
    {
        var userId = FirstNonEmpty(
            principal.FindFirst(ObjectIdClaimUri)?.Value,
            principal.FindFirst("oid")?.Value,
            principal.FindFirst(ClaimTypes.NameIdentifier)?.Value,
            principal.FindFirst("sub")?.Value);

        if (string.IsNullOrWhiteSpace(userId))
            return null;

        var displayName = FirstNonEmpty(
            principal.FindFirst("name")?.Value,
            principal.FindFirst(ClaimTypes.Name)?.Value);

        var email = FirstNonEmpty(
            principal.FindFirst("preferred_username")?.Value,
            principal.FindFirst("email")?.Value,
            principal.FindFirst(ClaimTypes.Email)?.Value,
            principal.FindFirst("upn")?.Value);

        return new UserContext(userId, displayName, email);
    }

    private UserContext? FromEasyAuthHeaders(IReadOnlyDictionary<string, string> headers)
    {
        if (headers.TryGetValue("X-MS-CLIENT-PRINCIPAL", out var encodedPrincipal) &&
            !string.IsNullOrWhiteSpace(encodedPrincipal))
        {
            try
            {
                var json = Encoding.UTF8.GetString(Convert.FromBase64String(encodedPrincipal));
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("claims", out var claimsElem) &&
                    claimsElem.ValueKind == JsonValueKind.Array)
                {
                    var claims = new List<Claim>();
                    foreach (var item in claimsElem.EnumerateArray())
                    {
                        var typ = item.TryGetProperty("typ", out var t) ? t.GetString() : null;
                        var val = item.TryGetProperty("val", out var v) ? v.GetString() : null;
                        if (!string.IsNullOrWhiteSpace(typ) && val is not null)
                            claims.Add(new Claim(typ, val));
                    }

                    var user = FromClaimsPrincipal(new ClaimsPrincipal(new ClaimsIdentity(claims)));
                    if (user is not null)
                        return user;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to parse X-MS-CLIENT-PRINCIPAL header.");
            }
        }

        if (headers.TryGetValue("X-MS-CLIENT-PRINCIPAL-ID", out var principalId) &&
            !string.IsNullOrWhiteSpace(principalId))
        {
            headers.TryGetValue("X-MS-CLIENT-PRINCIPAL-NAME", out var principalName);
            return new UserContext(principalId.Trim(), principalName, principalName);
        }

        return null;
    }

    private static string? FirstNonEmpty(params string?[] values) =>
        values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
}
