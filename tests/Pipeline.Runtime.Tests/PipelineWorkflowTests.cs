using Microsoft.Extensions.DependencyInjection;

using Pipeline.Core;

namespace Pipeline.Runtime.Tests;

[TestClass]
public sealed class PipelineWorkflowTests
{
    public sealed record PaintInput(string Color);

    public sealed class PaintLog
    {
        public List<string> Colors { get; } = [];
    }

    public sealed class PaintHouse(IPipelineBuilderFactory builders, IPipelineRuntime runtime, PaintLog log)
        : PipelineAction<PaintHouse, PaintInput>(builders, runtime)
    {
        public override PipelineDefinition Definition { get; } = new("paint-house", "Paint house");

        public override Task ExecuteAsync(PaintInput input, CancellationToken cancellationToken)
        {
            log.Colors.Add(input.Color);
            return Task.CompletedTask;
        }
    }

    [TestMethod]
    public async Task Action_is_registered_once_restored_and_executed()
    {
        var services = new ServiceCollection().AddLogging().AddPipeline();
        services.AddSingleton<PaintLog>();
        services.AddPipelineWorkflow<PaintHouse>().AddPipelineWorkflow<PaintHouse>();
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        var workflow = sp.GetRequiredService<PaintHouse>();
        var run = await workflow.RunAsync(new("Blue"), "tester");
        var store = sp.GetRequiredService<IPipelineStore>();
        var specification = (await store.GetSpecificationAsync(run.Id, default))!;
        var registrations = sp.GetServices<IPipelineDefinitionRegistration>().Where(x => x.DefinitionId == "paint-house");
        registrations.Count().Should().Be(1);
        var registration = registrations.Single();
        var plan = registration.Restore(specification);
        plan.Jobs.Single().Steps.Single().ServiceType.Should().Be(typeof(PaintHouse));
        sp.GetRequiredService<PaintLog>().Colors.Should().BeEmpty();

        var coordinator = sp.GetRequiredService<PipelineExecutionCoordinator>();
        for (var i = 0; i < 20 && await coordinator.AdvanceAsync(run.Id, default); i++) { }
        (await sp.GetRequiredService<IPipelineRuntime>().GetRunAsync(run.Id))!.Status.Should().Be(PipelineStatus.Completed);
        sp.GetRequiredService<PaintLog>().Colors.Should().Equal("Blue");

        Action invalid = () => registration.Restore(specification with { DefinitionVersion = 99 });
        invalid.Should().Throw<InvalidOperationException>();
        invalid = () => registration.Restore(specification with { InputJson = "null" });
        invalid.Should().Throw<InvalidOperationException>();
    }

    public sealed record Settings(string Prefix);

    public sealed class ConfiguredPaint(IPipelineBuilderFactory builders, IPipelineRuntime runtime, PaintLog log)
        : PipelineWorkflow<PaintInput, Settings>(builders, runtime)
    {
        public override PipelineDefinition Definition { get; } = new("configured-paint", "Configured paint");
        public static string CurrentPrefix { get; set; } = "original";
        protected override Settings CreateSettings(PaintInput input) => new(CurrentPrefix);
        protected override void Configure(IPipelineBuilder pipeline, PaintInput input, Settings settings)
        {
            var color = settings.Prefix + input.Color;
            pipeline.AddJob("paint").Step<ConfiguredPaint>("execute")
                .Execute((step, ct) => step.ExecuteAsync(color, ct));
        }

        public Task ExecuteAsync(string color, CancellationToken ct)
        {
            log.Colors.Add(color);
            return Task.CompletedTask;
        }
    }

    [TestMethod]
    public async Task Restoration_uses_saved_settings()
    {
        var services = new ServiceCollection().AddLogging().AddPipeline();
        services.AddSingleton<PaintLog>().AddPipelineWorkflow<ConfiguredPaint>();
        await using var provider = services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true });
        await using var scope = provider.CreateAsyncScope();
        var sp = scope.ServiceProvider;
        ConfiguredPaint.CurrentPrefix = "original";
        var run = await sp.GetRequiredService<ConfiguredPaint>().RunAsync(new("Blue"), "tester");
        ConfiguredPaint.CurrentPrefix = "changed";
        var coordinator = sp.GetRequiredService<PipelineExecutionCoordinator>();
        for (var i = 0; i < 20 && await coordinator.AdvanceAsync(run.Id, default); i++) { }
        sp.GetRequiredService<PaintLog>().Colors.Should().Equal("originalBlue");
    }
}
