namespace Pipeline.Runtime;

/// <summary>Releases a scheduled poll for immediate execution.</summary>
public sealed class PipelineScheduledJobService(
    IPipelineExecutionStore store, PipelineOperationGate gate, TimeProvider clock)
{
    /// <summary>Moves a waiting job's next check to now if it is still eligible.</summary>
    public Task<bool> StartNowAsync(Guid runId, string jobId, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(jobId);
        return gate.ExecuteAsync(async () =>
        {
            var snapshot = await store.LoadAsync(runId, cancellationToken);
            var now = clock.GetUtcNow();
            if (snapshot is null || snapshot.Run.Status != PipelineStatus.Running ||
                !snapshot.Jobs.Any(job => job.JobId == jobId && job.Status == JobExecutionStatus.Running))
            {
                return false;
            }

            var step = snapshot.Steps.SingleOrDefault(candidate => candidate.JobId == jobId &&
                candidate.Status == StepExecutionStatus.Waiting && candidate.NextAttemptAt > now &&
                (candidate.PollDeadline is null || candidate.PollDeadline > now));
            if (step is null)
            {
                return false;
            }

            var replacement = snapshot with
            {
                Steps = snapshot.Steps.Select(candidate => candidate == step
                    ? candidate with { NextAttemptAt = now }
                    : candidate).ToArray()
            };

            return await store.TrySaveAsync(replacement, snapshot.Run.Revision,
                $"Start now requested for job '{jobId}'.", null, cancellationToken,
                jobId: jobId, stepId: step.StepId);
        }, cancellationToken);
    }
}
