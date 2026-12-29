using Microsoft.Extensions.Hosting;

var builder = DistributedApplication.CreateBuilder(args);

var cache = builder.AddRedis("cache");

var apiService = builder
    .AddDotnetProject("apiservice", "../AspireApp1.ApiService/AspireApp1.ApiService.csproj")
    .WithHttpHealthCheck("/health");

var storage = builder.Configuration["Pipeline:Storage"];
if (storage is null && bool.TryParse(builder.Configuration["Pipeline:UseSqlServer"], out var useSqlServer) && useSqlServer)
{
    storage = "SqlServer";
}

// Integration tests start fresh containers without the developer's volume or DbGate.
var ephemeral = builder.Configuration["Pipeline:Ephemeral"] == "true";
switch (storage)
{
    case "PostgreSql":
        var postgres = builder.AddPostgres("pipeline-postgres");
        if (!ephemeral)
        {
            postgres.WithDataVolume().WithDbGate();
        }
        var postgresDatabase = postgres.AddDatabase("Pipeline");
        apiService.WithReference(postgresDatabase).WaitFor(postgresDatabase);
        break;
    case "SqlServer":
        var sql = builder.AddSqlServer("AspireApp1Sql");
        if (!ephemeral)
        {
            sql.WithDbGate();
        }
        var sqlDatabase = sql.AddDatabase("Pipeline");
        apiService.WithReference(sqlDatabase).WaitFor(sqlDatabase);
        break;
    case "InMemory":
    case null:
        break;
    default:
        throw new InvalidOperationException($"Unsupported Pipeline:Storage value '{storage}'.");
}

if (storage is not null)
{
    apiService.WithEnvironment("Pipeline__Storage", storage);
}

if (builder.Configuration["Pipeline:Processor"] is { } processor)
{
    apiService.WithEnvironment("Pipeline__Processor", processor);

    if (processor == "Hangfire" && builder.Environment.IsDevelopment())
    {
        apiService.WithUrlForEndpoint("http", _ => new()
        {
            Url = "/hangfire",
            DisplayText = "Hangfire Dashboard"
        });
    }
}

builder.AddDotnetProject("webfrontend", "../AspireApp1.Web/AspireApp1.Web.csproj")
    .WithExternalHttpEndpoints()
    .WithUrlForEndpoint("http", _ => new()
    {
        Url = "/pipeline",
        DisplayText = "Pipeline Dashboard"
    })
    .WithHttpHealthCheck("/health")
    .WithReference(cache)
    .WaitFor(cache)
    .WithReference(apiService)
    .WaitFor(apiService);

builder.Build().Run();
