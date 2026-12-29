# Patware.Pipeline.Persistence.PostgreSql

Store Pipeline runs, workflow inputs and settings, job and step state, outputs and logs in PostgreSQL. This .NET 10 package uses Npgsql and the shared Pipeline EF Core stores. Choose the built-in worker or Hangfire.

## Install

```shell
dotnet add package Patware.Pipeline.Persistence.PostgreSql --version 0.6.0
```

Provide an existing PostgreSQL database. Set `ConnectionStrings__Pipeline` through your host's configuration or secret store. For example, a local database might use `Host=localhost;Port=5432;Database=Pipeline;Username=pipeline` with credentials supplied separately.

## Register the built-in worker

In `Program.cs`, register Pipeline once, before building the host.

```csharp
using Pipeline.Persistence.PostgreSql;
using Pipeline.Runtime;

var connectionString = builder.Configuration.GetConnectionString("Pipeline")
    ?? throw new InvalidOperationException("ConnectionStrings:Pipeline is required.");

builder.Services.AddPipeline(options =>
{
    options.UsePostgreSql(connectionString);
});
```

Keep application workflow registrations and their step services in the executor. Retain historical workflow versions while stored runs depend on them. For a custom command timeout, use `options.UsePostgreSql(connectionString, pg => pg.CommandTimeout(60))`.

## Use Hangfire

Install the matching processor package.

```shell
dotnet add package Patware.Pipeline.Hangfire --version 0.6.0
```

Import `Pipeline.Hangfire` and replace the registration inside the callback with the following line.

```csharp
options.UsePostgreSql(connectionString).UseHangfire();
```

Hangfire prepares the `hangfire` schema in the same database and schedules recovery of unfinished runs. Pipeline's reset operation deletes Pipeline runs and their dependent data. It leaves Hangfire jobs intact.

## Verify initialization

On startup, Pipeline applies pending PostgreSQL migrations before hosted workers start. The database role needs permission to create and update the relevant schemas and objects. The package owns the migration assembly and history table. Consumers do not need to scaffold migrations.

```sql
SELECT "MigrationId", "ProductVersion"
FROM pipeline."SchemaVersions"
ORDER BY "MigrationId";
```

The first migration is `20261229183158_InitialCreate`. It creates `PipelineRuns`, `PipelineSpecifications`, `PipelineJobs`, `PipelineSteps` and `PipelineRunLogs` under `pipeline`. Quote mixed-case names in SQL.

Switching providers does not transfer existing runs or jobs. Plan any data transfer separately. Use UTC timestamps and make external actions safe to repeat during recovery.

## Try it locally

With Docker running, select the `PostgreSql` or `PostgreSqlHangfire` launch profile in [AspireApp1](https://github.com/patware/Patware.Pipeline/tree/main/SampleApplications/AspireApp1). Open DbGate from the Aspire dashboard to inspect the database.

[Database model](https://github.com/patware/Patware.Pipeline/blob/main/docs/architecture/DATABASE.md) · [Hangfire](https://github.com/patware/Patware.Pipeline/tree/main/src/Pipeline.Hangfire) · [Release notes](https://github.com/patware/Patware.Pipeline/releases/tag/v0.6.0)
