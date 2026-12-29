# Testing strategy

Six suites under tests cover Core, Runtime, Persistence, Hangfire, Blazor, and the HTTP transport boundary. AspireApp1.Tests separately verifies the distributed sample. Shared library settings configure MSTest, Fluent Assertions, NSubstitute, and Coverlet; individual projects override versions.

## Runners

global.json selects Microsoft.Testing.Platform for .NET 10. AspireApp1.Tests enables the executable MSTest runner:

```powershell
dotnet test --project SampleApplications/AspireApp1/AspireApp1.Tests/AspireApp1.Tests.csproj -- --minimum-expected-tests 12
```

The Aspire suite requires Docker for Redis and the database containers. Each of two tests runs with both the built-in worker and Hangfire on in-memory storage, SQL Server and PostgreSQL. One checks the frontend root. The other waits for a completed demo and verifies its logs and the rendered overview and details. Each case starts a separate AppHost with a five-minute timeout. Database cases skip DbGate and the developer's PostgreSQL volume.

The library projects enable the MSTest runner through `tests/Directory.Build.props`. Run them from the repository root without starting Docker.

```powershell
foreach ($project in Get-ChildItem tests/*/*.csproj) {
    dotnet test --project $project.FullName -c Release -- --minimum-expected-tests 1
    if ($LASTEXITCODE) { throw "Tests failed for $($project.BaseName)" }
}
```

Run `./Build.ps1 -IncludeAspire` to build the libraries, run both sets of tests and create local packages. See [Microsoft runner guidance](https://learn.microsoft.com/en-us/dotnet/core/testing/unit-testing-with-dotnet-test) for runner-specific options.

## Regression targets

| Suite | Targets |
| --- | --- |
| Core | Graph validation/order, bindings, conditions, freezing, serialization. |
| Runtime | Transitions, retry preservation, claims, scopes, local monitor projections, built-in registration. |
| Persistence | Store contracts, revisions, rollback, outputs, fencing, reset, registration. |
| Hangfire | Dispatch, scheduling/recovery, persisted signatures, enqueue failures. |
| Blazor | Views, filters/retry, load errors, disposal, rendering, ANSI encoding. |
| Transport | Endpoints/client round trips, status mapping, and prevention of retry POST replay under inherited policies. |
| Aspire | Backend execution and initial frontend HTML through remote monitoring. |

Tests use Arrange, Act, and Assert sections and propagate TestContext.CancellationToken. Shared/Samples.cs provides deterministic graphs and UTC readings; it does not simulate timer callbacks.

Coverage figures in older reports are historical, not fresh results. Merge reports rather than adding percentages when referenced libraries appear in several suites.

## Integration limits

The library suites use SQLite in-memory databases and substitute Hangfire clients. The Aspire cases exercise fresh databases and real workers. They do not verify upgrades of existing databases or recovery after a process restart. bUnit and initial HTML tests do not establish browser reconnection or interactive failover.

The maintainer reported Docker Desktop Kubernetes validation with both API replicas and pod interruption. Record run ID, executing owner, interruption, replacement invocation, and final persisted completion when testing lease recovery. Current checked-in Aspire tests do not automate Kubernetes pod deletion.

Validate real SQL migration upgrades, contention, lease renewal/loss, and idempotent business effects when changing those areas. See [Kubernetes checks](KUBERNETES.md), [recovery semantics](../architecture/RECONCILIATION.md), and [test suite guide](https://github.com/patware/Patware.Pipeline/blob/main/tests/README.md).
