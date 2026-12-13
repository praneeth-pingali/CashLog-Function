using System.Net;
using CashLog_Function.Auth;
using CashLog_Function.Models;
using CashLog_Function.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace CashLog_Function.Functions.Http;

public sealed class CategoryHttpFunctions(CashLogService service, EntraAuthService auth)
{
    [Function("ListCategoriesHttp")]
    public Task<HttpResponseData> ListCategories(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "api/categories")] HttpRequestData req,
        CancellationToken ct) =>
        HttpHelpers.ExecuteAsync(req, auth, async user =>
        {
            var items = await service.ListCategoriesAsync(user.UserId, ct);
            return await HttpHelpers.JsonAsync(req, HttpStatusCode.OK, items);
        }, ct);

    [Function("GetCategoryHttp")]
    public Task<HttpResponseData> GetCategory(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "api/categories/{id}")] HttpRequestData req,
        string id,
        CancellationToken ct) =>
        HttpHelpers.ExecuteAsync(req, auth, async user =>
        {
            var item = await service.GetCategoryAsync(user.UserId, id, ct);
            return await HttpHelpers.JsonAsync(req, HttpStatusCode.OK, item);
        }, ct);

    [Function("CreateCategoryHttp")]
    public Task<HttpResponseData> CreateCategory(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "api/categories")] HttpRequestData req,
        CancellationToken ct) =>
        HttpHelpers.ExecuteAsync(req, auth, async user =>
        {
            var body = await HttpHelpers.ReadJsonAsync<CreateCategoryRequest>(req, ct);
            var created = await service.CreateCategoryAsync(user.UserId, body, ct);
            return await HttpHelpers.JsonAsync(req, HttpStatusCode.Created, created);
        }, ct);

    [Function("UpdateCategoryHttp")]
    public Task<HttpResponseData> UpdateCategory(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", "patch", Route = "api/categories/{id}")] HttpRequestData req,
        string id,
        CancellationToken ct) =>
        HttpHelpers.ExecuteAsync(req, auth, async user =>
        {
            var body = await HttpHelpers.ReadJsonAsync<UpdateCategoryRequest>(req, ct);
            var updated = await service.UpdateCategoryAsync(user.UserId, id, body, ct);
            return await HttpHelpers.JsonAsync(req, HttpStatusCode.OK, updated);
        }, ct);

    [Function("DeleteCategoryHttp")]
    public Task<HttpResponseData> DeleteCategory(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "api/categories/{id}")] HttpRequestData req,
        string id,
        CancellationToken ct) =>
        HttpHelpers.ExecuteAsync(req, auth, async user =>
        {
            var force = HttpHelpers.GetBoolQuery(req, "force");
            await service.DeleteCategoryAsync(user.UserId, id, force, ct);
            return req.CreateResponse(HttpStatusCode.NoContent);
        }, ct);
}
