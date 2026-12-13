using System.Net;
using Microsoft.Azure.Cosmos;
using Microsoft.Extensions.Configuration;

namespace CashLog_Function.Services;

/// <summary>
/// Thin Cosmos DB data-access layer scoped to the user's partition key (/userId).
/// </summary>
public sealed class CashLogStore
{
    private readonly Container _container;

    public CashLogStore(CosmosClient cosmosClient, IConfiguration config)
    {
        var dbName = config["CosmosDb:DatabaseName"]
                     ?? config["CosmosDb__DatabaseName"]
                     ?? "cashlog";
        var containerName = config["CosmosDb:ContainerName"]
                            ?? config["CosmosDb__ContainerName"]
                            ?? "transactions";

        _container = cosmosClient.GetContainer(dbName, containerName);
    }

    public async Task<T?> GetByIdAsync<T>(string userId, string id, CancellationToken ct = default)
    {
        try
        {
            var response = await _container.ReadItemAsync<T>(id, new PartitionKey(userId), cancellationToken: ct);
            return response.Resource;
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            return default;
        }
    }

    public async Task<List<T>> QueryAsync<T>(string userId, QueryDefinition query, CancellationToken ct = default)
    {
        var results = new List<T>();
        var options = new QueryRequestOptions { PartitionKey = new PartitionKey(userId) };

        using var iterator = _container.GetItemQueryIterator<T>(query, requestOptions: options);
        while (iterator.HasMoreResults)
        {
            var page = await iterator.ReadNextAsync(ct);
            results.AddRange(page);
        }

        return results;
    }

    public async Task<T?> QueryFirstOrDefaultAsync<T>(string userId, QueryDefinition query, CancellationToken ct = default)
    {
        var options = new QueryRequestOptions
        {
            PartitionKey = new PartitionKey(userId),
            MaxItemCount = 1
        };

        using var iterator = _container.GetItemQueryIterator<T>(query, requestOptions: options);
        if (!iterator.HasMoreResults)
            return default;

        var page = await iterator.ReadNextAsync(ct);
        return page.FirstOrDefault();
    }

    public async Task<T> CreateAsync<T>(string userId, T item, CancellationToken ct = default)
    {
        var response = await _container.CreateItemAsync(item, new PartitionKey(userId), cancellationToken: ct);
        return response.Resource;
    }

    public async Task<T> ReplaceAsync<T>(string userId, string id, T item, CancellationToken ct = default)
    {
        var response = await _container.ReplaceItemAsync(item, id, new PartitionKey(userId), cancellationToken: ct);
        return response.Resource;
    }

    public async Task DeleteAsync(string userId, string id, CancellationToken ct = default)
    {
        try
        {
            await _container.DeleteItemAsync<object>(id, new PartitionKey(userId), cancellationToken: ct);
        }
        catch (CosmosException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            throw new NotFoundException($"Item '{id}' was not found.");
        }
    }

    public async Task ExecuteBatchAsync(string userId, Action<TransactionalBatch> configure, CancellationToken ct = default)
    {
        var batch = _container.CreateTransactionalBatch(new PartitionKey(userId));
        configure(batch);

        using var response = await batch.ExecuteAsync(ct);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException(
                $"Cosmos DB transactional batch failed with status {(int)response.StatusCode}: {response.ErrorMessage}");
        }
    }
}
