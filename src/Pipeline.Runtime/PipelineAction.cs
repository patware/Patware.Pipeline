using Pipeline.Core;

namespace Pipeline.Runtime;

/// <summary>Defines a workflow consisting of one asynchronous business action.</summary>
/// <typeparam name="TWorkflow">The concrete workflow type, resolved from dependency injection.</typeparam>
/// <typeparam name="TInput">The serializable input contract.</typeparam>
public abstract class PipelineAction<TWorkflow, TInput>(IPipelineBuilderFactory builders, IPipelineRuntime runtime)
    : PipelineWorkflow<TInput>(builders, runtime)
    where TWorkflow : PipelineAction<TWorkflow, TInput>
{
    /// <summary>Performs the action when the queued run is processed.</summary>
    public abstract Task ExecuteAsync(TInput input, CancellationToken cancellationToken);

    /// <inheritdoc />
    protected sealed override void Configure(IPipelineBuilder pipeline, TInput input)
    {
        pipeline.AddJob("action")
            .Step<TWorkflow>("execute")
            .Execute((step, ct) => step.ExecuteAsync(input, ct));
    }
}
