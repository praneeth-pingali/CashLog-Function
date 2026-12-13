using System.Text.Json.Serialization;

namespace CashLog_Function.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum AccountType
{
    Debit,
    Credit
}

/// <summary>
/// Represents a user-owned financial account stored in Cosmos DB.
/// </summary>
public sealed class Account
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string UserId { get; set; } = string.Empty;
    public string DocType { get; set; } = "account";
    public string Name { get; set; } = string.Empty;
    public AccountType AccountType { get; set; } = AccountType.Debit;
    public decimal Balance { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
