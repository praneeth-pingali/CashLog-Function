using System.Net;
using CashLog_Function.Auth;
using CashLog_Function.Models;
using CashLog_Function.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace CashLog_Function.Functions.Http;

public sealed class AccountHttpFunctions(CashLogService service, EntraAuthService auth)
{
    [Function("ListAccountsHttp")]
    public Task<HttpResponseData> ListAccounts(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "api/accounts")] HttpRequestData req,
        CancellationToken ct) =>
        HttpHelpers.ExecuteAsync(req, auth, async user =>
        {
            var items = await service.ListAccountsAsync(user.UserId, ct);
            return await HttpHelpers.JsonAsync(req, HttpStatusCode.OK, items);
        }, ct);

    [Function("GetAccountHttp")]
    public Task<HttpResponseData> GetAccount(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "api/accounts/{id}")] HttpRequestData req,
        string id,
        CancellationToken ct) =>
        HttpHelpers.ExecuteAsync(req, auth, async user =>
        {
            var item = await service.GetAccountAsync(user.UserId, id, ct);
            return await HttpHelpers.JsonAsync(req, HttpStatusCode.OK, item);
        }, ct);

    [Function("CreateAccountHttp")]
    public Task<HttpResponseData> CreateAccount(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "api/accounts")] HttpRequestData req,
        CancellationToken ct) =>
        HttpHelpers.ExecuteAsync(req, auth, async user =>
        {
            var body = await HttpHelpers.ReadJsonAsync<CreateAccountRequest>(req, ct);
            var created = await service.CreateAccountAsync(user.UserId, body, ct);
            return await HttpHelpers.JsonAsync(req, HttpStatusCode.Created, created);
        }, ct);

    [Function("UpdateAccountHttp")]
    public Task<HttpResponseData> UpdateAccount(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", "patch", Route = "api/accounts/{id}")] HttpRequestData req,
        string id,
        CancellationToken ct) =>
        HttpHelpers.ExecuteAsync(req, auth, async user =>
        {
            var body = await HttpHelpers.ReadJsonAsync<UpdateAccountRequest>(req, ct);
            var updated = await service.UpdateAccountAsync(user.UserId, id, body, ct);
            return await HttpHelpers.JsonAsync(req, HttpStatusCode.OK, updated);
        }, ct);

    [Function("DeleteAccountHttp")]
    public Task<HttpResponseData> DeleteAccount(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "api/accounts/{id}")] HttpRequestData req,
        string id,
        CancellationToken ct) =>
        HttpHelpers.ExecuteAsync(req, auth, async user =>
        {
            var force = HttpHelpers.GetBoolQuery(req, "force");
            await service.DeleteAccountAsync(user.UserId, id, force, ct);
            return req.CreateResponse(HttpStatusCode.NoContent);
        }, ct);

    [Function("TransferAccountsHttp")]
    public Task<HttpResponseData> Transfer(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "api/accounts/transfer")] HttpRequestData req,
        CancellationToken ct) =>
        HttpHelpers.ExecuteAsync(req, auth, async user =>
        {
            var body = await HttpHelpers.ReadJsonAsync<TransferRequest>(req, ct);
            var result = await service.TransferAsync(user.UserId, body, ct);
            return await HttpHelpers.JsonAsync(req, HttpStatusCode.OK, result);
        }, ct);
}
