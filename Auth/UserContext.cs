namespace CashLog_Function.Auth;

/// <summary>
/// Represents the authenticated Microsoft Entra ID user.
/// </summary>
public sealed record UserContext(
    string UserId,
    string? DisplayName = null,
    string? Email = null);
