namespace CashLog_Function.Models;

/// <summary>
/// Represents a user-owned transaction category stored in Cosmos DB.
/// </summary>
public sealed class Category
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string UserId { get; set; } = string.Empty;
    public string DocType { get; set; } = "category";
    public string Name { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}
