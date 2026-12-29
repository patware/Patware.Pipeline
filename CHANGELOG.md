# Changelog

User-visible changes are recorded here. `VERSION` is the current build version;
published releases are identified by package and release date below.

## Unreleased

## 0.6.0 - 2026.12.29

### Added

- Persist runs, step outputs and logs in PostgreSQL with `Patware.Pipeline.Persistence.PostgreSql` and `options.UsePostgreSql(connectionString)`. The package includes its own EF Core migrations.
- Use PostgreSQL with the built-in worker or chain `.UseHangfire()` to store jobs in the same database under the separate `hangfire` schema.
- Try all six storage and processor combinations in AspireApp1. The sample includes dashboard links, DbGate for both databases and two integration tests per combination.

### Changed

- Select storage and processing in Pipeline.Web with `Pipeline__Storage` and `Pipeline__Processor`. The defaults are SQL Server and the built-in worker. Set `Pipeline__Processor=Hangfire` to retain the previous sample behavior.
- Update Microsoft EF Core packages and local tooling to 10.0.15.

### Compatibility

- Existing SQL Server registrations and migration history are unchanged. Selecting PostgreSQL initializes a separate store. It does not copy SQL Server history, pending jobs or in-flight workflows.
- Custom processors that switch on `PipelinePersistenceKind` should handle the new `PostgreSql` value.

## 0.5.0 - 2026.12.17

### Added

- Add `NotBefore` to polling steps. Supply a timestamp or select a nullable timestamp from an earlier step's output.
- Persist the initial wait using the existing next-attempt timestamp. Both the built-in worker and Hangfire resume when due without holding a worker during the wait.
- Start the polling timeout at the first check. A null or past timestamp allows an immediate check.
- Add a **Start now** button to scheduled job cards. It releases the next waiting check through the local or HTTP monitor and dispatches it through the selected processor.

### Changed

- Update employee provisioning to schedule the first license check from the simulated AD sync schedule. Keep version 1 registered for existing runs and use version 2 for new submissions.
- Update polling documentation and set the shared package version to `0.5.0`.

### Compatibility

- Existing `Check` calls continue to work. Custom implementations of `IPollBuilder<TStep>` must implement the two new `NotBefore` methods.
- No database migration is required. Existing persisted runs retain their schedules.
- Custom implementations of `IPipelineMonitor` and `IPipelineRuntime` must implement `StartJobNowAsync`.

## 0.4.0 - 2026.12.17

### Added

- Add `PipelineAction<TWorkflow, TInput>` for single-action workflows.
- Add `PipelineWorkflow<TInput>` and `PipelineWorkflow<TInput, TSettings>` for typed workflows, including saved settings snapshots.
- Add `AddPipelineWorkflow<TWorkflow>()` to register workflows and their versioned restoration handlers together.

### Changed

- Update the employee provisioning sample to submit through `RunAsync` and use the typed workflow registration.
- Document single-action and multi-step authoring, submission, and restoration.
- Set the shared package version to `0.4.0`.

### Compatibility

- Existing published library APIs remain available. Existing low-level `PipelineRequest` and `IPipelineDefinitionRegistration` implementations can continue to be used.
- The web sample replaces `AssignLineEmployeeDefinition.Build` and `CreatePlan` with the workflow API and removes `AssignLineEmployeeRegistration`. Update code copied from the sample to use `RunAsync` and `AddPipelineWorkflow`.
- Keep existing definition IDs, versions, job and step IDs, and serialized contracts compatible when migrating stored runs. Register historical workflow versions while runs still reference them.

## 0.3.1

### Changed

- Centralized NuGet package release-note links so all eight libraries
  point to the GitHub release matching their package version.

### Added

- Release builds run all library test suites before creating packages,
  including transport tests.
- Added package-content validation and an isolated consumer smoke test.
- Added release preparation from a clean commit, with Aspire validation,
  extracted release notes, and SHA-256 artifact checksums.

### Fixed

- Removed redundant built-in pipeline registrations from Pipeline.Web,
  fixing duplicate LogFormatting definition errors.

## 0.3.0 - 2026.10.08

### Added

- `Patware.Pipeline.Contracts`: transport-independent `IPipelineMonitor`, display enums, run summaries, and execution views.
- `Patware.Pipeline.AspNetCore`: library-owned run-list, execution, and retry endpoints under `/api/pipeline`.
- `Patware.Pipeline.HttpClient`: `AddPipelineClient` for remote monitoring, fixed protocol JSON, missing-run handling, and resilience that does not automatically retry POST commands.
- `AddPipelinePages` and `PipelineRouter` for discovering library pages while retaining the host's layout and navigation configuration.
- Automatic registration of `NoOpStep`, `ExampleStep`, `LogFormattingStep`, `LogFormattingPipeline`, and `LogFormattingRegistration` in `AddPipeline`.
- Opt-in `RunLogFormattingDemoOnStartup` configuration; each enabled host startup submits a new demonstration run.
- Aspire sample with separate renderer and executor, transport tests, and an Aspire initial-rendering integration test.
- Dockerfiles and Kubernetes manifests for two frontend and two backend replicas, shared SQL Server persistence, Redis-backed Data Protection keys, and Traefik frontend session affinity.

### Changed

- Blazor depends on Contracts rather than Runtime/Core and queries `IPipelineMonitor` through local or HTTP implementations.
- Monitoring pages use `/pipeline` and `/pipeline/run/{RunId:guid}`.
- Overview responses contain run summaries and ordered job statuses without logs or step details.
- Snapshot refresh failures retain existing data, expose a generic error, and permit subsequent refresh; stale detail loads are discarded after navigation.
- Shared package version is `0.3.0`; documentation and API generation cover all eight libraries.

### Upgrade notes

- Remove explicit built-in definition registrations: appending them after `AddPipeline` can produce a duplicate definition ID/version.
- Update old page links and custom Blazor code using runtime execution types to use Contracts display types.
- Executor hosts call `AddPipeline` and `MapPipelineEndpoints`; remote renderer hosts call `AddPipelineClient` and `AddPipelinePages` and use `PipelineRouter`.
- Register host-wide HTTP defaults before `AddPipelineClient`. Its targeted experimental-API suppression replaces inherited resilience handlers to prevent command replay.
- Use shared durable persistence for multiple executor replicas. Definitions and historical versions must be available on every replica.

### Validation and limits

- Maintainer reported passing tests, continued operation of Pipeline.Web, and successful Docker Desktop Kubernetes operation with submissions through both API replicas and API pod interruption.
- Cross-replica lease recovery should be evidenced by one run's persisted logs before and after loss of its executing pod; the overview alone does not establish execution ownership.
- No exactly-once external-effect guarantee, durable lifecycle-event delivery, seamless Blazor circuit migration, or SQL/Redis high-availability guarantee is introduced.

## 0.2.0 - 2026.10.06

### Added

- Repository formatting, Git attributes, SDK selection, and Visual Studio setup.
- Shared build version sourced from `VERSION`.
- Contribution, branching, conduct, security, ownership, and support guidance.
- Pipeline Runs now includes a Jobs column with one status icon per job,
  displayed in pipeline order. Icons link directly to job logs and include
  job names and statuses in tooltips and screen-reader labels. Running jobs
  use animated icons that respect reduced-motion preferences.
- Added pipeline run lifecycle notifications for Queued, Started, Completed,
  Failed, and RetryRequested transitions.
- Applications can register scoped IPipelineRunEventHandler implementations
  to react to persisted transitions with either the built-in processor or Hangfire.
- Notifications include run identity, definition, title, submitter, committed
  revision, status, timestamp, and status text.
- Added injectable IPipelineStepContext for step services to access the
  current run ID, pipeline definition and version, title, submitter,
  run creation timestamp, job ID, and step ID.
- Context is initialized before step construction and scoped to each
  invocation, enabling attribution of business changes to pipeline runs.

### Changed

- SQL Server persistence now ships and automatically applies library-owned migrations before hosted workers start.
- Pipeline tables use the `pipeline` schema, with applied migrations tracked in `pipeline.SchemaVersions`.
- Consolidated the initial development migration history into `InitialPipelineSchema` in the persistence library.
- Removed the requirement for consuming applications to configure or apply pipeline migrations.
- Pipeline.Web now filters Entity Framework Core development logs to Warning
  and above, hiding routine SQL output while retaining warnings and errors.

### Existing baseline

- Execution runtime, in-memory storage, and retry support.
- Entity Framework Core persistence and Hangfire processing.
- Blazor monitoring components and a demo web host.
- MSTest suites for the five libraries.

### Compatibility

- Databases created using the previous host-owned migration history require a fresh development database or an explicit conversion plan.

## Patware.Pipeline.Core 0.1.0 - 2026-10-03

Initial release published to [NuGet.org](https://www.nuget.org/packages/Patware.Pipeline.Core/0.1.0).

### Added

- Typed workflow graphs with dependencies, conditions, output bindings, and polling.
- .NET 10 support with no package dependencies.

### Validation

- Successfully installed and built in a separate smoke-test project using the
  published package.

This release covers Core only; companion libraries have not yet been published.
