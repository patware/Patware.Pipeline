# Aspire distributed-hosting sample

This .NET 10 sample hosts Pipeline execution in AspireApp1.ApiService and Blazor monitoring in AspireApp1.Web. AspireApp1.AppHost orchestrates local development; it is not the application server deployed to Kubernetes.

## Run locally

Docker is needed for the Redis resource. From the repository root:

```powershell
dotnet run --project SampleApplications/AspireApp1/AspireApp1.AppHost/AspireApp1.AppHost.csproj
```

In the Aspire dashboard, select **Pipeline Dashboard** under **webfrontend** to open `/pipeline`. The default profile uses in-memory storage. `RunLogFormattingDemoOnStartup` submits the built-in demonstration on each API startup.

The frontend registers service defaults before AddPipelineClient and resolves `https+http://apiservice`. It uses PipelineRouter and AddPipelinePages. Redis provides output caching and shared Data Protection keys.

### Choose a launch profile

| Storage | Built-in processor | Hangfire |
| --- | --- | --- |
| In-memory | `InMemory` | `InMemoryHangfire` |
| PostgreSQL | `PostgreSql` | `PostgreSqlHangfire` |
| SQL Server | `SqlServer` | `SqlServerHangfire` |

Both in-memory profiles skip the database container and still use Redis for the frontend. Restarting the API clears run history and any in-memory Hangfire jobs. For any Hangfire profile, open **Hangfire Dashboard** under **apiservice**.

### Run with SQL Server

Select **SqlServer** for the built-in processor or **SqlServerHangfire** for Hangfire on **AspireApp1.AppHost** in Visual Studio. Both profiles start SQL Server with DbGate. To launch from the repository root, run one of these commands.

```powershell
dotnet run --project SampleApplications/AspireApp1/AspireApp1.AppHost --launch-profile SqlServer
dotnet run --project SampleApplications/AspireApp1/AspireApp1.AppHost --launch-profile SqlServerHangfire
```

With **SqlServerHangfire**, open **Hangfire Dashboard** under **apiservice** in Aspire.

### Run with PostgreSQL

Start Docker Desktop in Linux container mode. In Visual Studio, select **AspireApp1.AppHost** as the startup project, choose the **PostgreSql** launch profile and press F5. Alternatively, run this from the repository root.

```powershell
dotnet run --project SampleApplications/AspireApp1/AspireApp1.AppHost --launch-profile PostgreSql
```

Aspire starts PostgreSQL and Redis, creates the `Pipeline` database and passes its connection string to the API. No local PostgreSQL installation or manual password setup is required. The API applies the bundled migrations before starting the workers.

1. Wait for `pipeline-postgres`, `Pipeline`, `apiservice` and `webfrontend` in the Aspire dashboard.
2. Check the API logs for `Pipeline database is ready.` Open `/pipeline` on the frontend and note the completed demo run ID.
3. Stop and restart the same profile. The PostgreSQL data volume retains the earlier run alongside the new demo run.

### Run Hangfire with PostgreSQL

Select **PostgreSqlHangfire** on **AspireApp1.AppHost** in Visual Studio or run the following command from the repository root.

```powershell
dotnet run --project SampleApplications/AspireApp1/AspireApp1.AppHost --launch-profile PostgreSqlHangfire
```

The profile sets `Pipeline__Storage=PostgreSql` and `Pipeline__Processor=Hangfire`. The API hosts the workers. Hangfire creates its own `hangfire` schema in the same `Pipeline` database and leaves the existing `pipeline` schema and run history in place. No additional EF migration is needed.

1. In the Aspire dashboard, select **Hangfire Dashboard** under **apiservice**. The link is available locally in Development when Hangfire is selected.
2. Check **Servers** for an active worker server and **Recurring Jobs** for `pipeline-recovery`. Check **Succeeded** for completed jobs.
3. Open **webfrontend** at `/pipeline` and verify that the newest demo run completes. Refresh DbGate to see both schemas.

The processor defaults to `BuiltIn`. To return to the built-in worker, stop the AppHost and start the **PostgreSql** profile.

### Inspect the migration in DbGate

Open the DbGate endpoint in the Aspire dashboard. Select the PostgreSQL connection and the `Pipeline` database. After the API reports that the database is ready, refresh the `pipeline` schema and run this query in a SQL editor.

```sql
SELECT "MigrationId", "ProductVersion"
FROM pipeline."SchemaVersions"
ORDER BY "MigrationId";
```

Look for `20261229183158_InitialCreate`. The schema should also contain `PipelineRuns`, `PipelineJobs`, `PipelineSteps`, `PipelineRunLogs` and `PipelineSpecifications`.

The AppHost accepts `Pipeline__Storage` values `InMemory`, `SqlServer` and `PostgreSql`. The PostgreSql profile sets this value for you. With no explicit storage choice, the legacy `Pipeline__UseSqlServer=true` setting still provisions SQL Server. A standalone API supplied only with `ConnectionStrings__Pipeline` continues to assume SQL Server.

## Kubernetes

The checked-in Dockerfiles and k8s manifests deploy two frontends and two SQL-backed executors. Traefik balances HTTP traffic and pins browser sessions to their Blazor frontend. See the [complete deployment and verification guide](../../docs/development/KUBERNETES.md).

Sample endpoints /demo/log-formatting and /demo/probe are mapped only when Pipeline:EnableDemoEndpoints is true. They must be registered before app.Run. The delayed probe logs its executing pod and waits one minute so interruption and recovery can be inspected.

The manifests disable automatic demo submission, require shared persistence, expose orchestration health checks, and configure local HTTP access. X-Instance-Id identifies responding pods.

## Tests

```powershell
dotnet test --project SampleApplications/AspireApp1/AspireApp1.Tests/AspireApp1.Tests.csproj
```

The two Aspire tests run for all six storage and processor combinations in the table above, giving 12 cases. One checks the frontend root. The other waits for the API demo to complete and checks the rendered overview and run details.

Start Docker before running the suite. Each case starts its own AppHost with explicit storage and processor settings. Database cases use fresh containers without DbGate or the local PostgreSQL development volume. The first run may take longer while Docker downloads images.

Kubernetes pod deletion and browser circuit failover are covered separately in the Kubernetes guide.

The maintainer reported successful Kubernetes operation during API pod interruption. Shared SQL retains run history; recovery is lease-based and external actions may repeat. The single SQL and Redis instances in this local sample do not establish datastore high availability.
