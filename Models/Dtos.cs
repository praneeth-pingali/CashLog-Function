namespace CashLog_Function.Models;

public sealed record CreateAccountRequest(
    string Name,
    AccountType? AccountType = null,
    decimal? Balance = null);

public sealed record UpdateAccountRequest(
    string? Name = null,
    AccountType? AccountType = null,
    decimal? Balance = null);

public sealed record TransferRequest(
    string FromAccountId,
    string ToAccountId,
    decimal Amount);

public sealed record TransferResult(
    Account FromAccount,
    Account ToAccount,
    decimal Amount);

public sealed record CreateCategoryRequest(string Name);

public sealed record UpdateCategoryRequest(string Name);

public sealed record CreateTransactionRequest(
    TransactionType? Type = null,
    string? AccountId = null,
    string? AccountName = null,
    string? CategoryId = null,
    string? CategoryName = null,
    string? Description = null,
    decimal Amount = 0,
    DateTime? Date = null);

public sealed record UpdateTransactionRequest(
    TransactionType? Type = null,
    string? AccountId = null,
    string? AccountName = null,
    string? CategoryId = null,
    string? CategoryName = null,
    string? Description = null,
    decimal? Amount = null,
    DateTime? Date = null);

public sealed record TransactionFilter(
    int? Year = null,
    int? Month = null,
    string? CategoryId = null,
    string? CategoryName = null,
    string? AccountId = null,
    TransactionType? Type = null,
    int? Limit = null);

public sealed record CategoryTotal(
    string CategoryId,
    string CategoryName,
    decimal Total);

public sealed record StatsSummary(
    int? Year,
    int? Month,
    decimal NetWorth,
    decimal TotalIncome,
    decimal TotalExpenses,
    decimal NetCashFlow,
    IReadOnlyList<CategoryTotal> IncomeByCategory,
    IReadOnlyList<CategoryTotal> ExpensesByCategory,
    IReadOnlyList<Account> Accounts);
