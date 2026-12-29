using Microsoft.Extensions.DependencyInjection;

using Pipeline.Runtime;

namespace Pipeline.Persistence.EntityFrameworkCore;

/// <summary>
/// Provides shared Entity Framework Core service registrations
/// for Pipeline database providers.
/// </summary>
/// <remarks>
/// Database providers are responsible for registering their
/// database context factory before calling this registration method.
/// </remarks>
public static class PipelineEfCoreRegistration
{
    /// <summary>
    /// Registers the shared Pipeline persistence stores, step output
    /// reader, reset service, and database initializer.
    /// </summary>
    /// <param name="services">
    /// The service collection receiving the persistence services.
    /// </param>
    /// <returns>
    /// The supplied service collection for further configuration.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="services"/> is null.
    /// </exception>
    /// <remarks>
    /// The database provider must register a factory for
    /// <see cref="PipelineDbContext"/> before this method is called.
    /// </remarks>
    public static IServiceCollection AddPipelineEntityFrameworkCoreServices(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddSingleton<IPipelineStore, EfPipelineStore>();

        services.AddSingleton<IPipelineExecutionStore, EfPipelineExecutionStore>();

        services.AddScoped<IStepOutputReader, EfStepOutputReader>();

        services.AddSingleton<EfPipelineResetService>();

        services.AddSingleton<IPipelineResetService>(provider => provider.GetRequiredService<EfPipelineResetService>());

        services.AddHostedService<PipelineDatabaseInitializer>();

        return services;
    }
}