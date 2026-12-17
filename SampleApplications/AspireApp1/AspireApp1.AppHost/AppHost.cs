
var builder = DistributedApplication.CreateBuilder(args);

var cache = builder.AddRedis("cache");

var sqlServer = builder
    .AddSqlServer("AspireApp1Sql")
    .WithDbGate();

var hangfireDb = sqlServer.AddDatabase("hangfire");

var apiService = builder //.AddProject<Projects.AspireApp1_ApiService>("apiservice")
    .AddDotnetProject("apiservice", "../AspireApp1.ApiService/AspireApp1.ApiService.csproj")
    .WithHttpHealthCheck("/health");

builder //.AddProject<Projects.AspireApp1_Web>("webfrontend")
    .AddDotnetProject("webfrontend", "../AspireApp1.Web/AspireApp1.Web.csproj")
    .WithExternalHttpEndpoints()
    .WithHttpHealthCheck("/health")
    .WithReference(cache)
    .WaitFor(cache)
    .WithReference(apiService)
    .WaitFor(apiService);

builder.Build().Run();
