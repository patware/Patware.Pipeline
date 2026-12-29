# Patware.Pipeline.Runtime

**Give your background work a workflow—and every workflow a story you can follow.**

Patware.Pipeline.Runtime is the execution runtime for the [Pipeline ecosystem](https://github.com/patware/Patware.Pipeline). Turn C# workflow definitions into queued runs, coordinate their jobs and steps, inspect progress, and resume unfinished work after a failure.

Keep business actions in dependency-injected services. Describe dependencies, conditions, typed outputs, and polling with `Pipeline.Core`. Let the runtime move the work forward.

## What you get

- **Background execution:** a hosted worker processes queued runs in your application.
- **A simple starting point:** in-memory persistence works with a single `AddPipeline()` call.
- **Execution visibility:** query run metadata, ordered logs, and job and step snapshots.
- **Versioned workflows:** reconstruct plans from a definition ID, version, and serialized inputs and settings.
- **Retry without starting over:** reopen failed runs while preserving successful steps, outputs, and log history.
- **Room to grow:** select SQL Server or PostgreSQL persistence and Hangfire processing through companion libraries.

## Install

Requires **.NET 10**. Package version `0.3.0` is a pre-1.0 release; the public API may change.

Once available on your NuGet feed:

```shell
dotnet add package Patware.Pipeline.Runtime --version 0.6.0
```

The NuGet package name is `Patware.Pipeline.Runtime`; the runtime namespace is `Pipeline.Runtime`.

## Your first running pipeline

The included log-formatting example provides a small, complete introduction. In a .NET 10 console application, add `Microsoft.Extensions.Hosting` as well as this package, then use the following `Program.cs`:

```csharp
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Pipeline.Core.Pipelines;
using Pipeline.Runtime;

var builder = Host.CreateApplicationBuilder(args);

builder.Services.AddPipeline();

using var host = builder.Build();
await host.StartAsync();

using (var scope = host.Services.CreateScope())
{
    var definition = scope.ServiceProvider
        .GetRequiredService<LogFormattingPipeline>();
    var runtime = scope.ServiceProvider
        .GetRequiredService<IPipelineRuntime>();

    var run = await runtime.EnqueueAsync(
        definition.Build(createdBy: "quick-start"));

    Console.WriteLine($"Queued run: {run.Id}");
}

await host.WaitForShutdownAsync();
```

Keep the host running while work executes. The example writes formatting samples to the pipeline's stored logs; query them through the runtime or view them with the companion Blazor library. Error-level sample messages demonstrate formatting and do not fail this example.

`AddPipeline` automatically registers `NoOpStep`, `ExampleStep`, `LogFormattingStep`, `LogFormattingPipeline`, and its restoration registration. Remove explicit built-in registrations when upgrading; an ordinary registration appended afterward can introduce a duplicate definition ID/version.

For automatic submission at host startup:

```csharp
builder.Services.AddPipeline(options =>
{
    options.RunLogFormattingDemoOnStartup = true;
});
```

The option defaults to false and submits a new run on every enabled host startup. It is not a cluster-wide single-run seeder.

## Monitor locally or remotely

`AddPipeline` also registers a scoped `Pipeline.Contracts.IPipelineMonitor` adapter for display summaries, execution views, and retry through the selected runtime. The adapter keeps executor types out of renderers and retains scheduler-specific retry dispatch.

An executor host can expose it using `app.MapPipelineEndpoints()` from Patware.Pipeline.AspNetCore. A separate renderer registers `AddPipelineClient` from Patware.Pipeline.HttpClient instead of `AddPipeline`. See the [distributed-hosting guide](https://github.com/patware/Patware.Pipeline/blob/main/docs/architecture/DISTRIBUTED-HOSTING.md).

Multiple workers may use shared SQL Server or PostgreSQL storage. Every worker must register compatible definition versions. Local operation gates do not synchronize processes; persisted revisions and renewable leases coordinate ownership. External side effects may repeat after interruption, and lifecycle notifications remain process-local.

## Create your own workflow

For one business action, define its input and implement `PipelineAction`.

```csharp
using Pipeline.Core;
using Pipeline.Runtime;

public sealed record PaintInput(string Color);

public sealed class PaintHouse(
    IPipelineBuilderFactory builders, IPipelineRuntime runtime, IPainter painter)
    : PipelineAction<PaintHouse, PaintInput>(builders, runtime)
{
    public override PipelineDefinition Definition { get; } = new("paint-house", "Paint house");

    public override Task ExecuteAsync(PaintInput input, CancellationToken ct)
        => painter.PaintAsync(input.Color, ct);
}
```

Register the workflow and your `IPainter` implementation with dependency injection.

```csharp
services.AddPipeline();
services.AddPipelineWorkflow<PaintHouse>();
services.AddScoped<IPainter, Painter>();
```

Inject `PaintHouse` into your application service or endpoint, then queue it.

```csharp
var run = await paintHouse.RunAsync(new PaintInput(Color: "Blue"), createdBy, cancellationToken);
return run.Id;
```

`IPainter` and `Painter` are application services. The workflow and its dependencies are resolved in a new scope when the action executes. The runtime handles request creation, serialization and restoration.

### Workflows with multiple steps

Derive from `PipelineWorkflow<TInput>` and implement `Configure(IPipelineBuilder, TInput)` to describe jobs, steps, conditions and polling. Register the workflow with `AddPipelineWorkflow<TWorkflow>()` and register its step services in DI. Use `PipelineWorkflow<TInput, TSettings>` when settings must be captured at submission and reused on restoration. Override `CreateSettings` and the three-argument `Configure` in that case.

See the [employee provisioning workflow](https://github.com/patware/Patware.Pipeline/blob/main/src/Pipeline.Web/Pipelines/AssignLineEmployeeDefinition.cs) for a complete example. Its consumer is in [MyPipelines](https://github.com/patware/Patware.Pipeline/blob/main/src/Pipeline.Web/Services/MyPipelines.cs).

### Schedule the first poll

Use `.NotBefore(timestamp)` before `.Check(...)` to defer the first check. When the time comes from a producer, use `.NotBefore(preparationStep, result => result.FirstCheckAt)`. The producer must precede the poll in the same job or an ancestor job. A null or past timestamp allows an immediate check.

The runtime saves the waiting timestamp and releases the worker. The timeout starts with the first check; `every` controls subsequent unsuccessful checks. Hangfire schedules a coordination wake-up for the saved time.

Keep older workflow versions registered while stored runs reference them. Preserve their job and step IDs and input contracts. The lower-level `PipelineRequest` and `IPipelineDefinitionRegistration` APIs remain available for custom restoration.

## Follow the work

Use these calls with an injected `IPipelineRuntime` and a submitted run's ID:

```csharp
// Metadata, lifecycle status, and ordered logs.
var run = await runtime.GetRunAsync(runId, cancellationToken);

// Run metadata plus job and step execution state.
var execution = await runtime.GetExecutionAsync(runId, cancellationToken);

// Recent runs, newest first.
var recentRuns = await runtime.GetRunsAsync(
    skip: 0, take: 50, cancellationToken: cancellationToken);

// Resume a failed run's unfinished work.
var accepted = await runtime.RetryAsync(runId, cancellationToken);
```

Single-run queries return `null` when a run is missing. Retry returns `false` if the run is missing, is no longer failed, or changed concurrently. It can throw if a step is still running or the original definition cannot be restored.

Successful steps remain complete during retry. Design external side effects to tolerate repeated attempts: retry and recovery do not provide an exactly-once guarantee for calls to other systems.

## React to run lifecycle events

Implement `IPipelineRunEventHandler` and register it with dependency injection:

```csharp
builder.Services.AddScoped<
    IPipelineRunEventHandler,
    MyPipelineRunEventHandler>();
```

Handlers implement:

```csharp
Task HandleAsync(
    PipelineRunEvent notification,
    CancellationToken cancellationToken);
```

Notifications cover Queued, Started, Completed, Failed, and RetryRequested. They are queued only after the corresponding state change is successfully persisted. RetryRequested means a failed run was reopened to resume unfinished work; it retains the same run ID.

`AddPipeline()` registers the notification dispatcher for both the built-in processor and Hangfire. The application host must be running for delivery. Handlers execute sequentially in a new dependency-injection scope for each notification. Handler exceptions are logged without changing the persisted pipeline outcome.

Delivery is process-local and best-effort. Notifications can be lost during shutdown or a crash, and failed handlers are not automatically retried. Use a durable delivery mechanism when reactions must survive process failure.

For Blazor notifications, forward events through an application-owned UI notification service. Handler scopes are separate from Blazor circuit scopes. Separate worker and web processes require a cross-process transport.

## Choose storage and processing

`AddPipeline()` defaults to an in-memory store and the built-in hosted worker. In-memory runs, outputs, and logs are lost when the process ends.

Companion libraries add SQL Server persistence and Hangfire processing. After referencing those libraries:

```csharp
using Pipeline.Hangfire;
using Pipeline.Persistence.EntityFrameworkCore;
using Pipeline.Runtime;

builder.Services.AddPipeline(options =>
    options
        .UseSqlServer(connectionString)
        .UseHangfire());
```

For PostgreSQL, use `Patware.Pipeline.Persistence.PostgreSql`, import `Pipeline.Persistence.PostgreSql` and call `UsePostgreSql(connectionString)`. Both providers can use either processor. Hangfire uses storage matching the selected persistence configuration and registers startup recovery for unfinished runs.

Call AddPipeline once, choosing providers in that callback. When SQL Server or PostgreSQL persistence is selected, the persistence library applies its bundled migrations during host startup, before hosted workers begin processing. The host starts the selected processor automatically; application code does not need to call IPipelineRuntime.RunAsync.

## Complete the picture

| Companion library | Purpose |
| --- | --- |
| Pipeline.Core | Define graphs, job dependencies, conditions, typed outputs, and polling. |
| Pipeline.Contracts | Transport-independent display and monitoring contracts. |
| Pipeline.AspNetCore | Expose library-owned monitoring and retry endpoints. |
| Pipeline.HttpClient | Query a separate backend from a renderer host. |
| Pipeline.Persistence.EntityFrameworkCore | Store pipeline data and execution state in SQL Server through EF Core. |
| Pipeline.Hangfire | Dispatch and schedule work through Hangfire, with startup recovery. |
| Pipeline.Blazor | Display run history, progress, scoped logs, and manual retry controls. |

Find the demo application, source, and documentation in the [Pipeline repository](https://github.com/patware/Patware.Pipeline).

## License

[MIT](https://github.com/patware/Patware.Pipeline/blob/main/LICENSE).
