# Development conventions

Follow [.editorconfig](https://github.com/patware/Patware.Pipeline/blob/main/.editorconfig) and surrounding code. Projects enable nullable references and implicit usings. Preserve asynchronous APIs, cancellation propagation, immutable state records, and guard clauses. Public XML comments feed DocFX and must reflect behavior.

## Layer ownership

Place graph validation in Core; display contracts in Contracts; orchestration and provider-neutral state in Runtime; HTTP endpoints in AspNetCore; remote monitoring in HttpClient; EF entities/migrations in Persistence; scheduling in Hangfire; rendering in Blazor; business actions/configuration in the host. Keep executor/web/database/scheduler dependencies out of Contracts and transport dependencies out of Core.

Include XML documentation for public/protected members and design justification in remarks where useful. Tests use Arrange, Act, and Assert comments and propagate TestContext.CancellationToken to asynchronous operations.

## Adding a workflow

1. Implement and register services returning `Task`, `Task<T>`, or `Task<bool>`, ending with `CancellationToken`.
2. Define input/settings records and stable definition identity/version; snapshot configuration on submission.
3. Build a graph with stable IDs and supported expressions.
4. Register the workflow with `AddPipelineWorkflow<TWorkflow>()` to restore its graph from saved data.
5. Test restoration and the workflow's success, failure, output, skip, and polling behavior as applicable.

Use the [demo definition](https://github.com/patware/Patware.Pipeline/blob/main/src/Pipeline.Web/Pipelines/AssignLineEmployeeDefinition.cs) as the pattern. Keep historical versions compatible.

## Execution and persistence changes

Use injected `TimeProvider` for execution timestamps. Preserve revision and claim checks. Keep external calls outside database transactions. Do not recursively acquire `PipelineOperationGate`; steps currently execute while it is held, so awaiting submission/retry/reset through the same host can deadlock.

Make side effects tolerate repeated attempts and cancellation. Use `IPipelineStepContext` and `IPipelineStepLogger` within invocation scopes. An error log alone does not signal step failure.

Library maintainers own both migration sets. For a shared model change, run the following from the repository root. Set `ConnectionStrings__Pipeline` to a matching development connection string before each provider's commands.

```powershell
dotnet tool restore --tool-manifest dotnet-tools.json
$env:Pipeline__Processor = 'BuiltIn'
$env:Pipeline__Storage = 'SqlServer'
dotnet ef migrations add DescribeYourChange --project src/Pipeline.Persistence.EntityFrameworkCore --startup-project src/Pipeline.Web --context PipelineDbContext --output-dir Migrations
dotnet ef migrations has-pending-model-changes --project src/Pipeline.Persistence.EntityFrameworkCore --startup-project src/Pipeline.Web --context PipelineDbContext

$env:Pipeline__Storage = 'PostgreSql'
dotnet ef migrations add DescribeYourChange --project src/Pipeline.Persistence.PostgreSql --startup-project src/Pipeline.Web --context PipelineDbContext --output-dir Migrations
dotnet ef migrations has-pending-model-changes --project src/Pipeline.Persistence.PostgreSql --startup-project src/Pipeline.Web --context PipelineDbContext
```

Commit the migration, designer, and snapshot together. Validate fresh initialization, repeat startup, and upgrades on SQL Server and PostgreSQL. Consumers supply connection strings, not Pipeline migrations. See [CONTRIBUTING.md](https://github.com/patware/Patware.Pipeline/blob/main/CONTRIBUTING.md) and [testing](TESTING.md).
