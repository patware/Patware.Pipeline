using Hangfire;

using Pipeline.AspNetCore;
using Pipeline.Blazor;
using Pipeline.Hangfire;
using Pipeline.Persistence.EntityFrameworkCore;
using Pipeline.Persistence.PostgreSql;
using Pipeline.Runtime;
using Pipeline.Web.Components;
using Pipeline.Web.Pipelines;
using Pipeline.Web.Services;
using Pipeline.Web.Services.Fakes;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpContextAccessor();

// Add services to the container.
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();

var provider =
    builder.Configuration["Pipeline:Storage"]
    ?? "SqlServer";

var processor =
    builder.Configuration["Pipeline:Processor"]
    ?? "BuiltIn";

var useHangfire = string.Compare(processor, "Hangfire", StringComparison.OrdinalIgnoreCase) == 0;

builder.Services.AddPipeline(options =>
{
    switch (provider)
    {
        case "PostgreSql":
            options.UsePostgreSql(GetPipelineConnectionString(builder.Configuration));
            break;

        case "SqlServer":
            options.UseSqlServer(GetPipelineConnectionString(builder.Configuration));
            break;

        case "InMemory":
            break;

        default:
            throw new InvalidOperationException($"Unsupported storage provider: {provider}");
    }

    if (useHangfire)
        options.UseHangfire();
});


// ============ My stuff ==========================

builder.Services.AddSingleton<DirectorySimulator>();
builder.Services.AddSingleton<IActiveDirectory>(services => services.GetRequiredService<DirectorySimulator>());
builder.Services.AddSingleton<IMsGraph>(services => services.GetRequiredService<DirectorySimulator>());
builder.Services.AddSingleton<IMsTeams>(services => services.GetRequiredService<DirectorySimulator>());
builder.Services.AddSingleton<IDirectorySyncSchedule>(services => services.GetRequiredService<DirectorySimulator>());

builder.Services.AddScoped<Pipeline.Web.Services.IMyPipelines, Pipeline.Web.Services.MyPipelines>();

builder.Services.AddScoped<IPipelineRunEventHandler, PipelineRunNotificationHandler>();

builder.Services.AddPipelineWorkflow<AssignLineEmployeeDefinition>();
builder.Services.AddPipelineWorkflow<AssignLineEmployeeDefinitionV1>();

builder.Services.AddTransient<Pipeline.Web.Pipelines.Actions.PrepareEmployee>();

builder.Services.AddTransient<Pipeline.Web.Pipelines.Actions.CheckPhoneSystemLicense>();

builder.Services.AddTransient<Pipeline.Web.Pipelines.Actions.AssignPhoneNumber>();

builder.Services.AddTransient<Pipeline.Web.Pipelines.Actions.AssignCallingPolicy>();

builder.Services.AddTransient<Pipeline.Web.Pipelines.Actions.CheckEnterpriseVoiceEnabled>();

builder.Services.AddSingleton<Pipeline.Web.Repository.IRepo, Pipeline.Web.Repository.Fakes.RepoInMemory>();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseHttpsRedirection();

if (useHangfire)
{
    app.UseHangfireDashboard("/hangfire", new DashboardOptions
    {
        AppPath = "/simulator"
    });
}

app.UseAntiforgery();

app.MapStaticAssets();

app.MapPipelineEndpoints();

app.MapRazorComponents<App>()
    .AddPipelinePages()
    .AddInteractiveServerRenderMode();

app.Run();


/// <summary>
/// Retrieves the configured Pipeline database connection string.
/// </summary>
/// <param name="configuration">
/// The application configuration.
/// </param>
/// <returns>
/// The configured Pipeline database connection string.
/// </returns>
/// <exception cref="InvalidOperationException">
/// The Pipeline connection string is missing or blank.
/// </exception>
static string GetPipelineConnectionString(
    IConfiguration configuration)
{
    var connectionString =
        configuration.GetConnectionString("Pipeline");

    if (string.IsNullOrWhiteSpace(connectionString))
    {
        throw new InvalidOperationException(
            "Connection string 'Pipeline' is missing.");
    }

    return connectionString;
}