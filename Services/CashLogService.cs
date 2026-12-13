using CashLog_Function.Models;
using Microsoft.Azure.Cosmos;

namespace CashLog_Function.Services;

/// <summary>
/// Shared domain service for Accounts, Categories, Transactions, Transfers, and Stats.
/// </summary>
public sealed class CashLogService(CashLogStore store)
{
    // -------------------- Accounts --------------------

    public async Task<IReadOnlyList<Account>> ListAccountsAsync(string userId, CancellationToken ct = default)
    {
        var query = new QueryDefinition("SELECT * FROM c WHERE c.docType = 'account'");
        var items = await store.QueryAsync<Account>(userId, query, ct);
        return items.OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<Account> GetAccountAsync(string userId, string accountId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(accountId))
            throw new ValidationException("Account id is required.");

        var item = await store.GetByIdAsync<Account>(userId, accountId.Trim(), ct);
        if (item is null || item.DocType != "account")
            throw new NotFoundException($"Account '{accountId}' was not found.");

        return item;
    }

    public async Task<Account> CreateAccountAsync(string userId, CreateAccountRequest req, CancellationToken ct = default)
    {
        var name = RequireName(req.Name, "Account name");
        await EnsureUniqueAccountNameAsync(userId, name, excludeId: null, ct);

        var now = DateTime.UtcNow;
        var account = new Account
        {
            UserId = userId,
            Name = name,
            AccountType = req.AccountType ?? AccountType.Debit,
            Balance = req.Balance ?? 0m,
            CreatedAt = now,
            UpdatedAt = now
        };

        return await store.CreateAsync(userId, account, ct);
    }

    public async Task<Account> UpdateAccountAsync(string userId, string accountId, UpdateAccountRequest req, CancellationToken ct = default)
    {
        var account = await GetAccountAsync(userId, accountId, ct);

        if (req.Name is not null)
        {
            var newName = RequireName(req.Name, "Account name");
            if (!newName.Equals(account.Name, StringComparison.OrdinalIgnoreCase))
                await EnsureUniqueAccountNameAsync(userId, newName, account.Id, ct);

            account.Name = newName;
        }

        if (req.AccountType.HasValue)
            account.AccountType = req.AccountType.Value;

        if (req.Balance.HasValue)
            account.Balance = req.Balance.Value;

        account.UpdatedAt = DateTime.UtcNow;
        return await store.ReplaceAsync(userId, account.Id, account, ct);
    }

    public async Task DeleteAccountAsync(string userId, string accountId, bool force = false, CancellationToken ct = default)
    {
        var account = await GetAccountAsync(userId, accountId, ct);

        if (!force)
        {
            var refQuery = new QueryDefinition(
                "SELECT TOP 1 c.id FROM c WHERE c.docType = 'transaction' AND c.accountId = @accountId")
                .WithParameter("@accountId", account.Id);
            var existing = await store.QueryFirstOrDefaultAsync<IdOnly>(userId, refQuery, ct);
            if (existing is not null)
                throw new ConflictException($"Account '{account.Name}' has transactions. Delete them first or pass force=true.");
        }

        await store.DeleteAsync(userId, account.Id, ct);
    }

    public async Task<TransferResult> TransferAsync(string userId, TransferRequest req, CancellationToken ct = default)
    {
        if (req.Amount <= 0)
            throw new ValidationException("Transfer amount must be greater than zero.");
        if (string.IsNullOrWhiteSpace(req.FromAccountId) || string.IsNullOrWhiteSpace(req.ToAccountId))
            throw new ValidationException("Both source and destination account IDs are required.");
        if (req.FromAccountId.Trim() == req.ToAccountId.Trim())
            throw new ValidationException("Source and destination accounts must be different.");

        var from = await GetAccountAsync(userId, req.FromAccountId, ct);
        var to = await GetAccountAsync(userId, req.ToAccountId, ct);

        if (from.AccountType == AccountType.Debit && from.Balance < req.Amount)
            throw new ValidationException($"Insufficient balance in debit account '{from.Name}'.");

        var now = DateTime.UtcNow;
        from.Balance -= req.Amount;
        from.UpdatedAt = now;
        to.Balance += req.Amount;
        to.UpdatedAt = now;

        await store.ExecuteBatchAsync(userId, batch =>
        {
            batch.ReplaceItem(from.Id, from);
            batch.ReplaceItem(to.Id, to);
        }, ct);

        return new TransferResult(from, to, req.Amount);
    }

    // -------------------- Categories --------------------

    public async Task<IReadOnlyList<Category>> ListCategoriesAsync(string userId, CancellationToken ct = default)
    {
        var query = new QueryDefinition("SELECT * FROM c WHERE c.docType = 'category'");
        var items = await store.QueryAsync<Category>(userId, query, ct);
        return items.OrderBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<Category> GetCategoryAsync(string userId, string categoryId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(categoryId))
            throw new ValidationException("Category id is required.");

        var item = await store.GetByIdAsync<Category>(userId, categoryId.Trim(), ct);
        if (item is null || item.DocType != "category")
            throw new NotFoundException($"Category '{categoryId}' was not found.");

        return item;
    }

    public async Task<Category> CreateCategoryAsync(string userId, CreateCategoryRequest req, CancellationToken ct = default)
    {
        var name = RequireName(req.Name, "Category name");
        await EnsureUniqueCategoryNameAsync(userId, name, excludeId: null, ct);

        var now = DateTime.UtcNow;
        var category = new Category
        {
            UserId = userId,
            Name = name,
            CreatedAt = now,
            UpdatedAt = now
        };

        return await store.CreateAsync(userId, category, ct);
    }

    public async Task<Category> UpdateCategoryAsync(string userId, string categoryId, UpdateCategoryRequest req, CancellationToken ct = default)
    {
        var category = await GetCategoryAsync(userId, categoryId, ct);
        var newName = RequireName(req.Name, "Category name");

        if (!newName.Equals(category.Name, StringComparison.OrdinalIgnoreCase))
            await EnsureUniqueCategoryNameAsync(userId, newName, category.Id, ct);

        category.Name = newName;
        category.UpdatedAt = DateTime.UtcNow;
        return await store.ReplaceAsync(userId, category.Id, category, ct);
    }

    public async Task DeleteCategoryAsync(string userId, string categoryId, bool force = false, CancellationToken ct = default)
    {
        var category = await GetCategoryAsync(userId, categoryId, ct);

        if (!force)
        {
            var refQuery = new QueryDefinition(
                "SELECT TOP 1 c.id FROM c WHERE c.docType = 'transaction' AND c.categoryId = @categoryId")
                .WithParameter("@categoryId", category.Id);
            var existing = await store.QueryFirstOrDefaultAsync<IdOnly>(userId, refQuery, ct);
            if (existing is not null)
                throw new ConflictException($"Category '{category.Name}' is used by transactions. Pass force=true to delete anyway.");
        }

        await store.DeleteAsync(userId, category.Id, ct);
    }

    // -------------------- Transactions --------------------

    public async Task<IReadOnlyList<Transaction>> ListTransactionsAsync(
        string userId,
        TransactionFilter filter,
        CancellationToken ct = default)
    {
        var (startUtc, endUtc) = ResolveDateRange(filter.Year, filter.Month);

        var clauses = new List<string> { "c.docType = 'transaction'" };
        var parameters = new List<(string Name, object Value)>();

        if (startUtc.HasValue && endUtc.HasValue)
        {
            clauses.Add("c.date >= @startUtc AND c.date < @endUtc");
            parameters.Add(("@startUtc", startUtc.Value));
            parameters.Add(("@endUtc", endUtc.Value));
        }

        if (!string.IsNullOrWhiteSpace(filter.AccountId))
        {
            clauses.Add("c.accountId = @accountId");
            parameters.Add(("@accountId", filter.AccountId.Trim()));
        }

        if (!string.IsNullOrWhiteSpace(filter.CategoryId))
        {
            clauses.Add("c.categoryId = @categoryId");
            parameters.Add(("@categoryId", filter.CategoryId.Trim()));
        }

        if (filter.Type.HasValue)
        {
            clauses.Add("c.type = @type");
            parameters.Add(("@type", filter.Type.Value.ToString()));
        }

        var topClause = filter.Limit is > 0 && string.IsNullOrWhiteSpace(filter.CategoryName)
            ? $"TOP {filter.Limit.Value} "
            : string.Empty;

        var sql = $"SELECT {topClause}* FROM c WHERE {string.Join(" AND ", clauses)} ORDER BY c.date DESC";
        var builtQuery = new QueryDefinition(sql);
        foreach (var (name, value) in parameters)
            builtQuery.WithParameter(name, value);

        var items = await store.QueryAsync<Transaction>(userId, builtQuery, ct);

        if (!string.IsNullOrWhiteSpace(filter.CategoryName))
        {
            var catFilter = filter.CategoryName.Trim();
            items = items
                .Where(t => t.CategoryName.Equals(catFilter, StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        if (filter.Limit is > 0 && items.Count > filter.Limit.Value)
            items = items.Take(filter.Limit.Value).ToList();

        return items;
    }

    public async Task<Transaction> GetTransactionAsync(string userId, string transactionId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(transactionId))
            throw new ValidationException("Transaction id is required.");

        var item = await store.GetByIdAsync<Transaction>(userId, transactionId.Trim(), ct);
        if (item is null || item.DocType != "transaction")
            throw new NotFoundException($"Transaction '{transactionId}' was not found.");

        return item;
    }

    public async Task<Transaction> CreateTransactionAsync(string userId, CreateTransactionRequest req, CancellationToken ct = default)
    {
        if (req.Amount <= 0)
            throw new ValidationException("Transaction amount must be greater than zero.");

        var type = req.Type ?? TransactionType.Expense;
        var account = await ResolveAccountAsync(userId, req.AccountId, req.AccountName, ct);
        var (categoryId, categoryName) = await ResolveCategoryAsync(userId, req.CategoryId, req.CategoryName, ct);

        var delta = SignedDelta(type, req.Amount);
        if (account.AccountType == AccountType.Debit && account.Balance + delta < 0)
            throw new ValidationException($"Insufficient balance in debit account '{account.Name}'.");

        var now = DateTime.UtcNow;
        var tx = new Transaction
        {
            UserId = userId,
            Type = type,
            AccountId = account.Id,
            AccountName = account.Name,
            CategoryId = categoryId,
            CategoryName = categoryName,
            Description = req.Description?.Trim() ?? string.Empty,
            Amount = req.Amount,
            Date = NormalizeUtc(req.Date) ?? now,
            CreatedAt = now,
            UpdatedAt = now
        };

        account.Balance += delta;
        account.UpdatedAt = now;

        await store.ExecuteBatchAsync(userId, batch =>
        {
            batch.CreateItem(tx);
            batch.ReplaceItem(account.Id, account);
        }, ct);

        return tx;
    }

    public async Task<Transaction> UpdateTransactionAsync(
        string userId,
        string transactionId,
        UpdateTransactionRequest req,
        CancellationToken ct = default)
    {
        var tx = await GetTransactionAsync(userId, transactionId, ct);

        var newType = req.Type ?? tx.Type;
        var newAmount = req.Amount ?? tx.Amount;
        if (newAmount <= 0)
            throw new ValidationException("Transaction amount must be greater than zero.");

        var oldAccount = await store.GetByIdAsync<Account>(userId, tx.AccountId, ct);
        var oldDelta = SignedDelta(tx.Type, tx.Amount);

        var targetAccountSpecified = !string.IsNullOrWhiteSpace(req.AccountId) || !string.IsNullOrWhiteSpace(req.AccountName);
        var newAccount = targetAccountSpecified
            ? await ResolveAccountAsync(userId, req.AccountId, req.AccountName, ct)
            : oldAccount ?? throw new NotFoundException($"Account '{tx.AccountId}' was not found.");

        var (categoryId, categoryName) = (!string.IsNullOrWhiteSpace(req.CategoryId) || !string.IsNullOrWhiteSpace(req.CategoryName))
            ? await ResolveCategoryAsync(userId, req.CategoryId, req.CategoryName, ct)
            : (tx.CategoryId, tx.CategoryName);

        var newDelta = SignedDelta(newType, newAmount);
        var now = DateTime.UtcNow;

        tx.Type = newType;
        tx.Amount = newAmount;
        tx.AccountId = newAccount.Id;
        tx.AccountName = newAccount.Name;
        tx.CategoryId = categoryId;
        tx.CategoryName = categoryName;
        if (req.Description is not null)
            tx.Description = req.Description.Trim();
        if (req.Date.HasValue)
            tx.Date = NormalizeUtc(req.Date)!.Value;
        tx.UpdatedAt = now;

        if (oldAccount is not null && oldAccount.Id == newAccount.Id)
        {
            var revertedBalance = newAccount.Balance - oldDelta;
            if (newAccount.AccountType == AccountType.Debit && revertedBalance + newDelta < 0)
                throw new ValidationException($"Insufficient balance in debit account '{newAccount.Name}'.");

            newAccount.Balance = revertedBalance + newDelta;
            newAccount.UpdatedAt = now;

            await store.ExecuteBatchAsync(userId, batch =>
            {
                batch.ReplaceItem(tx.Id, tx);
                batch.ReplaceItem(newAccount.Id, newAccount);
            }, ct);
        }
        else
        {
            if (newAccount.AccountType == AccountType.Debit && newAccount.Balance + newDelta < 0)
                throw new ValidationException($"Insufficient balance in debit account '{newAccount.Name}'.");

            newAccount.Balance += newDelta;
            newAccount.UpdatedAt = now;

            if (oldAccount is not null)
            {
                oldAccount.Balance -= oldDelta;
                oldAccount.UpdatedAt = now;
            }

            await store.ExecuteBatchAsync(userId, batch =>
            {
                batch.ReplaceItem(tx.Id, tx);
                batch.ReplaceItem(newAccount.Id, newAccount);
                if (oldAccount is not null)
                    batch.ReplaceItem(oldAccount.Id, oldAccount);
            }, ct);
        }

        return tx;
    }

    public async Task DeleteTransactionAsync(string userId, string transactionId, CancellationToken ct = default)
    {
        var tx = await GetTransactionAsync(userId, transactionId, ct);
        var account = await store.GetByIdAsync<Account>(userId, tx.AccountId, ct);

        if (account is not null && account.DocType == "account")
        {
            account.Balance -= SignedDelta(tx.Type, tx.Amount);
            account.UpdatedAt = DateTime.UtcNow;

            await store.ExecuteBatchAsync(userId, batch =>
            {
                batch.DeleteItem(tx.Id);
                batch.ReplaceItem(account.Id, account);
            }, ct);
        }
        else
        {
            await store.DeleteAsync(userId, tx.Id, ct);
        }
    }

    // -------------------- Stats --------------------

    public async Task<StatsSummary> GetStatsAsync(string userId, int? year, int? month, CancellationToken ct = default)
    {
        var accounts = await ListAccountsAsync(userId, ct);
        var transactions = await ListTransactionsAsync(userId, new TransactionFilter(Year: year, Month: month), ct);

        var incomeRows = transactions.Where(t => t.Type == TransactionType.Income && t.Amount > 0).ToList();
        var expenseRows = transactions.Where(t => t.Type == TransactionType.Expense && t.Amount > 0).ToList();

        var totalIncome = incomeRows.Sum(t => t.Amount);
        var totalExpenses = expenseRows.Sum(t => t.Amount);

        static List<CategoryTotal> GroupByCategory(IEnumerable<Transaction> rows) =>
            rows.GroupBy(t => (t.CategoryId, Name: string.IsNullOrWhiteSpace(t.CategoryName) ? "General" : t.CategoryName))
                .Select(g => new CategoryTotal(g.Key.CategoryId, g.Key.Name, g.Sum(x => x.Amount)))
                .OrderByDescending(c => c.Total)
                .ToList();

        return new StatsSummary(
            Year: year ?? (month.HasValue ? DateTime.UtcNow.Year : null),
            Month: month,
            NetWorth: accounts.Sum(a => a.Balance),
            TotalIncome: totalIncome,
            TotalExpenses: totalExpenses,
            NetCashFlow: totalIncome - totalExpenses,
            IncomeByCategory: GroupByCategory(incomeRows),
            ExpensesByCategory: GroupByCategory(expenseRows),
            Accounts: accounts);
    }

    // -------------------- Helpers --------------------

    private static decimal SignedDelta(TransactionType type, decimal amount) =>
        type == TransactionType.Income ? amount : -amount;

    private static string RequireName(string? value, string fieldLabel)
    {
        var trimmed = value?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            throw new ValidationException($"{fieldLabel} is required.");
        return trimmed;
    }

    private static DateTime? NormalizeUtc(DateTime? dt)
    {
        if (!dt.HasValue)
            return null;

        return dt.Value.Kind switch
        {
            DateTimeKind.Utc => dt.Value,
            DateTimeKind.Local => dt.Value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(dt.Value, DateTimeKind.Utc)
        };
    }

    private static (DateTime? StartUtc, DateTime? EndUtc) ResolveDateRange(int? year, int? month)
    {
        if (!year.HasValue && !month.HasValue)
            return (null, null);

        var effectiveYear = year ?? DateTime.UtcNow.Year;
        if (effectiveYear < 1 || effectiveYear > 9999)
            throw new ValidationException("Year must be between 1 and 9999.");

        if (month.HasValue)
        {
            if (month.Value < 1 || month.Value > 12)
                throw new ValidationException("Month must be between 1 and 12.");

            var start = new DateTime(effectiveYear, month.Value, 1, 0, 0, 0, DateTimeKind.Utc);
            return (start, start.AddMonths(1));
        }

        var yearStart = new DateTime(effectiveYear, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        return (yearStart, yearStart.AddYears(1));
    }

    private async Task EnsureUniqueAccountNameAsync(string userId, string name, string? excludeId, CancellationToken ct)
    {
        var accounts = await ListAccountsAsync(userId, ct);
        if (accounts.Any(a => a.Id != excludeId && a.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            throw new ConflictException($"An account named '{name}' already exists.");
    }

    private async Task EnsureUniqueCategoryNameAsync(string userId, string name, string? excludeId, CancellationToken ct)
    {
        var categories = await ListCategoriesAsync(userId, ct);
        if (categories.Any(c => c.Id != excludeId && c.Name.Equals(name, StringComparison.OrdinalIgnoreCase)))
            throw new ConflictException($"A category named '{name}' already exists.");
    }

    private async Task<Account> ResolveAccountAsync(string userId, string? accountId, string? accountName, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(accountId))
            return await GetAccountAsync(userId, accountId, ct);

        if (!string.IsNullOrWhiteSpace(accountName))
        {
            var accounts = await ListAccountsAsync(userId, ct);
            var match = accounts.FirstOrDefault(a => a.Name.Equals(accountName.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                return match;

            throw new NotFoundException($"Account '{accountName}' was not found.");
        }

        throw new ValidationException("Either accountId or accountName is required.");
    }

    private async Task<(string CategoryId, string CategoryName)> ResolveCategoryAsync(
        string userId,
        string? categoryId,
        string? categoryName,
        CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(categoryId))
        {
            var cat = await GetCategoryAsync(userId, categoryId, ct);
            return (cat.Id, cat.Name);
        }

        if (!string.IsNullOrWhiteSpace(categoryName))
        {
            var categories = await ListCategoriesAsync(userId, ct);
            var match = categories.FirstOrDefault(c => c.Name.Equals(categoryName.Trim(), StringComparison.OrdinalIgnoreCase));
            if (match is not null)
                return (match.Id, match.Name);

            throw new NotFoundException($"Category '{categoryName}' was not found.");
        }

        return (string.Empty, "General");
    }

    private sealed record IdOnly(string Id);
}
