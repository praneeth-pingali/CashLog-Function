using System.Net;
using CashLog_Function.Auth;
using CashLog_Function.Models;
using CashLog_Function.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace CashLog_Function.Functions.Http;

public sealed class TransactionHttpFunctions(CashLogService service, EntraAuthService auth)
{
    [Function("ListTransactionsHttp")]
    public Task<HttpResponseData> ListTransactions(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "api/transactions")] HttpRequestData req,
        CancellationToken ct) =>
        HttpHelpers.ExecuteAsync(req, auth, async user =>
        {
            var filter = new TransactionFilter(
                Year: HttpHelpers.GetIntQuery(req, "year"),
                Month: HttpHelpers.GetIntQuery(req, "month"),
                CategoryId: HttpHelpers.GetQuery(req, "categoryId"),
                CategoryName: HttpHelpers.GetQuery(req, "category"),
                AccountId: HttpHelpers.GetQuery(req, "accountId"),
                Type: HttpHelpers.GetEnumQuery<TransactionType>(req, "type"),
                Limit: HttpHelpers.GetIntQuery(req, "limit"));

            var items = await service.ListTransactionsAsync(user.UserId, filter, ct);
            return await HttpHelpers.JsonAsync(req, HttpStatusCode.OK, items);
        }, ct);

    [Function("GetTransactionHttp")]
    public Task<HttpResponseData> GetTransaction(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "api/transactions/{id}")] HttpRequestData req,
        string id,
        CancellationToken ct) =>
        HttpHelpers.ExecuteAsync(req, auth, async user =>
        {
            var item = await service.GetTransactionAsync(user.UserId, id, ct);
            return await HttpHelpers.JsonAsync(req, HttpStatusCode.OK, item);
        }, ct);

    [Function("CreateTransactionHttp")]
    public Task<HttpResponseData> CreateTransaction(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "api/transactions")] HttpRequestData req,
        CancellationToken ct) =>
        HttpHelpers.ExecuteAsync(req, auth, async user =>
        {
            var body = await HttpHelpers.ReadJsonAsync<CreateTransactionRequest>(req, ct);
            var created = await service.CreateTransactionAsync(user.UserId, body, ct);
            return await HttpHelpers.JsonAsync(req, HttpStatusCode.Created, created);
        }, ct);

    [Function("UpdateTransactionHttp")]
    public Task<HttpResponseData> UpdateTransaction(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", "patch", Route = "api/transactions/{id}")] HttpRequestData req,
        string id,
        CancellationToken ct) =>
        HttpHelpers.ExecuteAsync(req, auth, async user =>
        {
            var body = await HttpHelpers.ReadJsonAsync<UpdateTransactionRequest>(req, ct);
            var updated = await service.UpdateTransactionAsync(user.UserId, id, body, ct);
            return await HttpHelpers.JsonAsync(req, HttpStatusCode.OK, updated);
        }, ct);

    [Function("DeleteTransactionHttp")]
    public Task<HttpResponseData> DeleteTransaction(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "api/transactions/{id}")] HttpRequestData req,
        string id,
        CancellationToken ct) =>
        HttpHelpers.ExecuteAsync(req, auth, async user =>
        {
            await service.DeleteTransactionAsync(user.UserId, id, ct);
            return req.CreateResponse(HttpStatusCode.NoContent);
        }, ct);
}
