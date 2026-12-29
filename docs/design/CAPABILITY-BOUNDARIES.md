# Capability boundaries

An enum, interface name, or demo placeholder does not establish a complete feature.

| Capability | Current implementation |
| --- | --- |
| Dependencies/branching | Static job DAG, one output-based condition per job |
| Parallelism | One live step per run; global gate further serializes a process |
| Waiting | Persisted Boolean polling with interval/deadline |
| Approvals/signals/callbacks | No first-class implementation |
| Retry | Explicit failed-run reopening, preserving successes |
| Cancellation | Cooperative invocation/host cancellation; no user cancel-run API |
| Recovery | Active discovery and lease reclamation; durable only with durable storage |
| External effects | Repetition possible; no compensation/exactly-once guarantee |
| Persistence | In-memory, SQL Server or PostgreSQL. SQLite is used in store tests. |
| Events | Best-effort process-local notifications |
| Security/tenancy | Host-owned; no per-run principal or tenant policy |
| Monitoring | Contracts-based local/HTTP Blazor polling and stored logs; no dedicated metrics exporter |
| Distributed hosts | Separate renderer/executor and SQL-backed replicas; no portable executable-plan transport |
| Frontend failover | Affinity and shared keys; existing circuits do not migrate between pods |
| Retention | All-runs reset; no age-based retention |
| Demo | Simulated directory/Graph/Teams; other MyPipelines operations remain placeholders |

Future proposals should address persistence, restart behavior, ownership, compatibility, and tests. See [architecture](../architecture/ARCHITECTURE.md), [state semantics](../architecture/STATE-MACHINES.md), and [test limits](../development/TESTING.md).
