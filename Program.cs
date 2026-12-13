using Azure.Identity;
using CashLog_Function.Auth;
using CashLog_Function.Services;
using Microsoft.Azure.Cosmos;
using Microsoft.Azure.Functions.Worker.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = FunctionsApplication.CreateBuilder(args);
builder.ConfigureFunctionsWebApplication();

builder.Services.AddSingleton(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var options = new CosmosClientOptions
    {
        Serializer = new SystemTextJsonCosmosSerializer()
    };

    var connStr = config["CosmosDb:ConnectionString"] ?? config["CosmosDb__ConnectionString"];
    if (!string.IsNullOrWhiteSpace(connStr))
        return new CosmosClient(connStr, options);

    var endpoint = config["CosmosDb:AccountEndpoint"] ?? config["CosmosDb__AccountEndpoint"];
    if (!string.IsNullOrWhiteSpace(endpoint))
        return new CosmosClient(endpoint, new DefaultAzureCredential(), options);

    throw new InvalidOperationException(
        "Configure either CosmosDb:ConnectionString or CosmosDb:AccountEndpoint.");
});

builder.Services.AddSingleton<EntraAuthService>();
builder.Services.AddSingleton<CashLogStore>();
builder.Services.AddSingleton<CashLogService>();

builder.Build().Run();
