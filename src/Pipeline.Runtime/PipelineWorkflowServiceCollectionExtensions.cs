using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

using Pipeline.Core;

namespace Pipeline.Runtime;

/// <summary>Registers typed workflows for submission and versioned restoration.</summary>
public static class PipelineWorkflowServiceCollectionExtensions
{
    /// <summary>Registers a workflow and its restoration handler. Register its step services in DI as usual.</summary>
    public static IServiceCollection AddPipelineWorkflow<TWorkflow>(this IServiceCollection services)
        where TWorkflow : class, IPipelineDefinitionRegistration
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddScoped<TWorkflow>();
        services.TryAddEnumerable(ServiceDescriptor.Scoped<IPipelineDefinitionRegistration, WorkflowRegistration<TWorkflow>>());
        return services;
    }

    private sealed class WorkflowRegistration<TWorkflow>(TWorkflow workflow) : IPipelineDefinitionRegistration
        where TWorkflow : class, IPipelineDefinitionRegistration
    {
        public string DefinitionId => workflow.DefinitionId;
        public int DefinitionVersion => workflow.DefinitionVersion;
        public PipelinePlan Restore(PipelineExecutionSpecification specification) => workflow.Restore(specification);
    }
}
