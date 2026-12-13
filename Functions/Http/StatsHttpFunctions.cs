using System.Net;
using CashLog_Function.Auth;
using CashLog_Function.Services;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Http;

namespace CashLog_Function.Functions.Http;

public sealed class StatsHttpFunctions(CashLogService service, EntraAuthService auth)
{
    [Function("HealthHttp")]
    public Task<HttpResponseData> Health(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "api/health")] HttpRequestData req) =>
        HttpHelpers.JsonAsync(req, HttpStatusCode.OK, new { status = "ok" });

    [Function("MeHttp")]
    public Task<HttpResponseData> Me(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "api/me")] HttpRequestData req,
        CancellationToken ct) =>
        HttpHelpers.ExecuteAsync(req, auth, user =>
            HttpHelpers.JsonAsync(req, HttpStatusCode.OK, user), ct);

    [Function("GetStatsHttp")]
    public Task<HttpResponseData> GetStats(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "api/stats")] HttpRequestData req,
        CancellationToken ct) =>
        HttpHelpers.ExecuteAsync(req, auth, async user =>
        {
            var year = HttpHelpers.GetIntQuery(req, "year");
            var month = HttpHelpers.GetIntQuery(req, "month");
            var stats = await service.GetStatsAsync(user.UserId, year, month, ct);
            return await HttpHelpers.JsonAsync(req, HttpStatusCode.OK, stats);
        }, ct);
}
