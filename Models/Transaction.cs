using System.Text.Json.Serialization;

namespace CashLog_Function.Models;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TransactionType
{
    Expense,
    Income
}

/// <summary>
/// Represents a user-owned expense or income entry stored in Cosmos DB.
/// </summary>
public sealed class Transaction
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string UserId { get; set; } = string.Empty;
    public string DocType { get; set; } = "transaction";
    public TransactionType Type { get; set; } = TransactionType.Expense;
    public string AccountId { get; set; } = string.Empty;
    public string AccountName { get; set; } = string.Empty;
    public string CategoryId { get; set; } = string.Empty;
    public string CategoryName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime Date { get; set; } = DateTime.UtcNow;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
