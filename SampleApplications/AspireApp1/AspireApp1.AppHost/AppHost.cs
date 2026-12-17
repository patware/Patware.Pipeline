
var builder = DistributedApplication.CreateBuilder(args);

var cache = builder.AddRedis("cache");

var apiService = builder
    .AddDotnetProject("apiservice", "../AspireApp1.ApiService/AspireApp1.ApiService.csproj")
    .WithHttpHealthCheck("/health");

if (bool.TryParse(builder.Configuration["Pipeline:UseSqlServer"], out var useSqlServer) && useSqlServer)
{
    var sql = builder.AddSqlServer("AspireApp1Sql").WithDbGate();
    var pipeline = sql.AddDatabase("Pipeline");
    apiService.WithReference(pipeline).WaitFor(pipeline);
}

builder.AddDotnetProject("webfrontend", "../AspireApp1.Web/AspireApp1.Web.csproj")
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithReference(cache)
    .WaitFor(cache)
    .WithReference(apiService)
    .WaitFor(apiService);

builder.Build().Run();
