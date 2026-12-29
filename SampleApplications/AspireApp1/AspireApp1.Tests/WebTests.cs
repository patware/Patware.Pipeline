using Microsoft.Extensions.Logging;

namespace AspireApp1.Tests;

/// <summary>
/// Verifies frontend availability across the supported Pipeline configurations.
/// </summary>
[TestClass]
public class WebTests
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Gets or sets the context supplied by MSTest.
    /// </summary>
    public TestContext TestContext { get; set; } = null!;

    /// <summary>
    /// Verifies that the frontend root responds after the backend is healthy.
    /// </summary>
    /// <param name="storage">The Pipeline storage provider.</param>
    /// <param name="processor">The Pipeline execution processor.</param>
    /// <returns>A task representing the test.</returns>
    [TestMethod]
    [DynamicData(nameof(PipelineTestCases.Combinations), typeof(PipelineTestCases))]
    public async Task GetWebResourceRootReturnsOkStatusCode(string storage, string processor)
    {
        // Arrange
        using var timeoutCancellation = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);

        timeoutCancellation.CancelAfter(DefaultTimeout);

        var cancellationToken = timeoutCancellation.Token;

        var appHost = await PipelineTestCases.CreateAsync(storage, processor, cancellationToken);

        appHost.Services.AddLogging(logging =>
        {
            logging.SetMinimumLevel(LogLevel.Debug);
            // Override the logging filters from the app's configuration
            logging.AddFilter(appHost.Environment.ApplicationName, LogLevel.Debug);
            logging.AddFilter("Aspire.", LogLevel.Debug);
        });

        appHost.Services.ConfigureHttpClientDefaults(clientBuilder =>
        {
            clientBuilder.AddStandardResilienceHandler();
        });

        await using var app = await appHost.BuildAsync(cancellationToken);

        await app.StartAsync(cancellationToken);

        // Act
        using var httpClient = app.CreateHttpClient("webfrontend");

        await app.ResourceNotifications.WaitForResourceHealthyAsync("webfrontend", cancellationToken);

        using var response = await httpClient.GetAsync("/", cancellationToken);

        // Assert
        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
    }
}
