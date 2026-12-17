using System.Text.Json;

using Pipeline.Core;

namespace Pipeline.Runtime;

/// <summary>Defines a versioned workflow with typed input and a snapshot of its settings.</summary>
public abstract class PipelineWorkflow<TInput, TSettings>(
    IPipelineBuilderFactory builders,
    IPipelineRuntime runtime) : IPipelineDefinitionRegistration
{
    /// <summary>Gets the stable identity and version of this workflow.</summary>
    public abstract PipelineDefinition Definition { get; }

    /// <summary>Captures settings for a new run. The snapshot is reused when restoring it.</summary>
    protected abstract TSettings CreateSettings(TInput input);

    /// <summary>Describes the graph using the supplied input and saved settings.</summary>
    protected abstract void Configure(IPipelineBuilder pipeline, TInput input, TSettings settings);

    /// <summary>Gets the title displayed for a run.</summary>
    protected virtual string GetTitle(TInput input) => Definition.DisplayName;

    /// <summary>Validates input before a new run is submitted.</summary>
    protected virtual void ValidateInput(TInput input) { }

    /// <summary>Builds a request using a snapshot of the current settings.</summary>
    public PipelineRequest CreateRequest(TInput input, string createdBy)
    {
        ArgumentNullException.ThrowIfNull(input);
        ValidateInput(input);
        var settings = CreateSettings(input);
        return PipelineRequest.Create(Definition, GetTitle(input), createdBy, input, settings,
            CreatePlan(input, settings));
    }

    /// <summary>Queues a run and returns its identifier and initial state.</summary>
    public Task<PipelineRun> RunAsync(TInput input, string createdBy, CancellationToken cancellationToken = default)
        => runtime.EnqueueAsync(CreateRequest(input, createdBy), cancellationToken);

    private PipelinePlan CreatePlan(TInput input, TSettings settings)
    {
        var pipeline = builders.Create(Definition);
        Configure(pipeline, input, settings);
        return pipeline.Build();
    }

    string IPipelineDefinitionRegistration.DefinitionId => Definition.Id;
    int IPipelineDefinitionRegistration.DefinitionVersion => Definition.Version;

    PipelinePlan IPipelineDefinitionRegistration.Restore(PipelineExecutionSpecification specification)
    {
        ArgumentNullException.ThrowIfNull(specification);
        if (specification.DefinitionId != Definition.Id || specification.DefinitionVersion != Definition.Version)
        {
            throw new InvalidOperationException("The specification does not match this workflow.");
        }

        var input = JsonSerializer.Deserialize<TInput>(specification.InputJson);
        var settings = JsonSerializer.Deserialize<TSettings>(specification.SettingsJson);
        if (input is null || settings is null)
        {
            throw new InvalidOperationException("Pipeline input and settings are required.");
        }

        return CreatePlan(input, settings);
    }
}

/// <summary>Defines a versioned workflow that only needs caller input.</summary>
public abstract class PipelineWorkflow<TInput>(IPipelineBuilderFactory builders, IPipelineRuntime runtime)
    : PipelineWorkflow<TInput, EmptyPipelineSettings>(builders, runtime)
{
    /// <summary>Describes the graph using the supplied input.</summary>
    protected abstract void Configure(IPipelineBuilder pipeline, TInput input);

    /// <inheritdoc />
    protected sealed override EmptyPipelineSettings CreateSettings(TInput input) => new();

    /// <inheritdoc />
    protected sealed override void Configure(IPipelineBuilder pipeline, TInput input, EmptyPipelineSettings settings)
        => Configure(pipeline, input);
}

/// <summary>Represents a workflow without additional settings.</summary>
public sealed record EmptyPipelineSettings;
