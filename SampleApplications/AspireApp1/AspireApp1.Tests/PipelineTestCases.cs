namespace AspireApp1.Tests;

/// <summary>
/// Supplies the supported Pipeline configurations to both distributed tests.
/// </summary>
internal static class PipelineTestCases
{
    /// <summary>
    /// Gets each storage provider paired with each processor.
    /// </summary>
    public static IEnumerable<object[]> Combinations =>
        from storage in new[] { "InMemory", "SqlServer", "PostgreSql" }
        from processor in new[] { "BuiltIn", "Hangfire" }
        select new object[] { storage, processor };

    /// <summary>
    /// Configures an isolated AppHost before it constructs the resource graph.
    /// </summary>
    /// <param name="storage">The Pipeline storage provider.</param>
    /// <param name="processor">The Pipeline execution processor.</param>
    /// <param name="cancellationToken">Cancels AppHost creation.</param>
    /// <returns>The configured Aspire test builder.</returns>
    public static Task<IDistributedApplicationTestingBuilder> CreateAsync(
        string storage, string processor, CancellationToken cancellationToken) =>
        DistributedApplicationTestingBuilder.CreateAsync<Projects.AspireApp1_AppHost>(
            [
                $"--Pipeline:Storage={storage}",
                $"--Pipeline:Processor={processor}",
                "--Pipeline:Ephemeral=true"
            ],
            cancellationToken);
}
