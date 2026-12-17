using global::Hangfire;
using global::Hangfire.Common;
using global::Hangfire.States;

using Microsoft.Extensions.DependencyInjection;

using Pipeline.Core;
using Pipeline.Runtime;
using Pipeline.Tests.Shared;

namespace Pipeline.Hangfire.Tests;

[TestClass]
public class HangfireTests
{
    private readonly IBackgroundJobClient _client = Substitute.For<IBackgroundJobClient>();
    private readonly IPipelineExecutionStore _execution = Substitute.For<IPipelineExecutionStore>();
    private readonly IPipelineStore _store = Substitute.For<IPipelineStore>();

    [TestMethod]
    public async Task Recovery_dispatches_only_runs_still_active_with_recovery_flag()
    {
        var active = Samples.Run();
        var complete = Samples.Run() with { Status = PipelineStatus.Completed };
        var missing = Guid.NewGuid();
        _execution.ListActiveRunIdsAsync(default).Returns([active.Id, complete.Id, missing]);
        _store.GetAsync(active.Id).Returns(active);
        _store.GetAsync(complete.Id).Returns(complete);
        await new PipelineRecoveryJob(_execution, _store, _client).ExecuteAsync(default);
        _client.Received(1).Create(Arg.Is<Job>(j => j.Type == typeof(PipelineRunJob) && (Guid)j.Args[0] == active.Id && (string)j.Args[1] == active.Title && (bool)j.Args[2]), Arg.Any<EnqueuedState>());
        _client.Received(1).Create(Arg.Any<Job>(), Arg.Any<IState>());
    }

    [TestMethod]
    public async Task Startup_registers_minutely_recovery_and_immediate_discovery()
    {
        var recurring = Substitute.For<IRecurringJobManager>();
        var startup = new PipelineHangfireStartupService(recurring, _client);
        await startup.StartAsync(default);
        recurring.Received(1).AddOrUpdate("pipeline-recovery", Arg.Is<Job>(j => j.Type == typeof(PipelineRecoveryJob)), "* * * * *", Arg.Any<RecurringJobOptions>());
        _client.Received(1).Create(Arg.Is<Job>(j => j.Type == typeof(PipelineRecoveryJob)), Arg.Any<EnqueuedState>());
        await startup.StopAsync(default);
    }

    [TestMethod]
    public async Task Cancelled_startup_does_not_dispatch()
    {
        var recurring = Substitute.For<IRecurringJobManager>();
        var startup = new PipelineHangfireStartupService(recurring, _client);
        Func<Task> start = () => startup.StartAsync(new CancellationToken(true));
        await start.Should().ThrowAsync<OperationCanceledException>();
        _client.ReceivedCalls().Should().BeEmpty();
        recurring.ReceivedCalls().Should().BeEmpty();
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Enqueue_persists_run_even_when_dispatch_fails(bool failDispatch)
    {
        using var provider = Services();
        if (failDispatch) _client.Create(Arg.Any<Job>(), Arg.Any<IState>()).Returns(_ => throw new InvalidOperationException("offline"));
        var runtime = provider.GetRequiredService<IPipelineRuntime>();
        var run = await runtime.EnqueueAsync(Samples.Request());
        (await runtime.GetRunAsync(run.Id)).Should().BeEquivalentTo(run);
        (await runtime.GetRunsAsync()).Should().ContainSingle().Which.Id.Should().Be(run.Id);
        _client.Received(1).Create(Arg.Is<Job>(j => j.Type == typeof(PipelineRunJob) && (Guid)j.Args[0] == run.Id && !(bool)j.Args[2]), Arg.Any<EnqueuedState>());
        await runtime.Awaiting(x => x.RunAsync(default)).Should().ThrowAsync<InvalidOperationException>();
    }

    [TestMethod]
    public async Task Run_job_selects_step_and_step_job_requests_further_coordination()
    {
        using var provider = Services();
        var runtime = provider.GetRequiredService<IPipelineRuntime>();
        var run = await runtime.EnqueueAsync(Samples.Request());
        _client.ClearReceivedCalls();
        using var scope = provider.CreateScope();
        await scope.ServiceProvider.GetRequiredService<PipelineRunJob>().ExecuteAsync(run.Id, run.Title, false, default);
        _client.Received(1).Create(Arg.Is<Job>(j => j.Type == typeof(PipelineStepJob) && (string)j.Args[2] == "job" && (string)j.Args[3] == "step" && (int)j.Args[4] == 1), Arg.Any<EnqueuedState>());
        _client.ClearReceivedCalls();
        await scope.ServiceProvider.GetRequiredService<PipelineStepJob>().ExecuteAsync(run.Id, run.Title, "job", "step", 1, default);
        _client.Received(1).Create(Arg.Is<Job>(j => j.Type == typeof(PipelineRunJob)), Arg.Any<EnqueuedState>());
        (await runtime.GetExecutionAsync(run.Id))!.Steps[0].Status.Should().Be(StepExecutionStatus.Succeeded);
    }

    [TestMethod]
    public async Task Missing_run_compatibility_entry_point_does_not_schedule()
    {
        using var provider = Services();
        using var scope = provider.CreateScope();
        await scope.ServiceProvider.GetRequiredService<PipelineRunJob>().ExecuteAsync(Guid.NewGuid(), true, default);
        _client.ReceivedCalls().Should().BeEmpty();
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Waiting_run_schedules_due_time_but_recovery_does_not_duplicate_wakeup(bool recovery)
    {
        var clock = new TestClock();
        using var gate = new PipelineOperationGate();
        var memory = new InMemoryPipelineStore(clock, gate);
        var run = Samples.Run() with { Status = PipelineStatus.Running };
        await memory.CreateAsync(run, Samples.Request());
        var snapshot = (await memory.LoadAsync(run.Id, default))!;
        var due = clock.Now.AddMinutes(1);
        await memory.TrySaveAsync(snapshot with
        {
            Jobs = [snapshot.Jobs[0] with { Status = JobExecutionStatus.Running }],
            Steps = [snapshot.Steps[0] with { Status = StepExecutionStatus.Waiting, NextAttemptAt = due, PollDeadline = due.AddMinutes(1) }]
        }, 0, "waiting", null, default);
        var definitions = Substitute.For<IPipelineDefinitionRegistry>();
        definitions.Restore(Arg.Any<PipelineExecutionSpecification>()).Returns(Samples.Plan());

        var coordinator = new PipelineExecutionCoordinator(
            memory,
            memory,
            definitions,
            Substitute.For<IStepArgumentBinder>(),
            Substitute.For<IStepInvoker>(),
            clock,
            gate,
            new PipelineRunEventQueue());

        await new PipelineRunJob(coordinator, memory, _client, clock).ExecuteAsync(run.Id, run.Title, recovery, default);
        if (recovery) _client.ReceivedCalls().Should().BeEmpty();
        else _client.Received(1).Create(Arg.Is<Job>(j => j.Type == typeof(PipelineRunJob)), Arg.Is<ScheduledState>(s => s.EnqueueAt == due.UtcDateTime));
    }

    [TestMethod]
    public async Task Initial_poll_start_schedules_a_wakeup_without_dispatching_a_check()
    {
        var clock = new TestClock();
        var due = clock.Now.AddMinutes(28);
        var builder = new PipelineBuilderFactory().Create(new("scheduled", "Scheduled"));
        builder.AddJob("wait").Poll<ITestStep>("check").NotBefore(due)
            .Check((s, ct) => s.Poll(ct), TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5));
        var plan = builder.Build();
        var services = new ServiceCollection().AddLogging();
        services.AddSingleton<TimeProvider>(clock);
        services.AddPipeline(options => options.UseHangfire());
        services.AddSingleton(_client);
        var registration = Substitute.For<IPipelineDefinitionRegistration>();
        registration.DefinitionId.Returns("scheduled");
        registration.DefinitionVersion.Returns(1);
        registration.Restore(Arg.Any<PipelineExecutionSpecification>()).Returns(plan);
        services.AddSingleton(registration);
        using var provider = services.BuildServiceProvider();
        var run = await provider.GetRequiredService<IPipelineRuntime>().EnqueueAsync(Samples.Request(plan));
        _client.ClearReceivedCalls();
        using var scope = provider.CreateScope();
        await scope.ServiceProvider.GetRequiredService<PipelineRunJob>().ExecuteAsync(run.Id, run.Title, false, default);
        _client.Received(1).Create(Arg.Is<Job>(j => j.Type == typeof(PipelineRunJob)), Arg.Is<ScheduledState>(s => s.EnqueueAt == due.UtcDateTime));
        _client.ReceivedCalls().Count().Should().Be(1);
        _client.ClearReceivedCalls();
        (await provider.GetRequiredService<IPipelineRuntime>().StartJobNowAsync(run.Id, "wait")).Should().BeTrue();
        _client.Received(1).Create(Arg.Is<Job>(j => j.Type == typeof(PipelineRunJob) && (Guid)j.Args[0] == run.Id), Arg.Any<EnqueuedState>());
    }

    [TestMethod]
    public async Task Retry_dispatches_reopened_run_and_ignores_ineligible_run()
    {
        using var provider = Services();
        var runtime = provider.GetRequiredService<IPipelineRuntime>();
        var run = await runtime.EnqueueAsync(Samples.Request());
        _client.ClearReceivedCalls();
        (await runtime.RetryAsync(run.Id)).Should().BeFalse();
        _client.ReceivedCalls().Should().BeEmpty();
        var store = provider.GetRequiredService<IPipelineStore>();
        await store.TryUpdateAsync(run with { Revision = 1, Status = PipelineStatus.Failed }, 0);
        (await runtime.RetryAsync(run.Id)).Should().BeTrue();
        _client.Received(1).Create(Arg.Is<Job>(j => j.Type == typeof(PipelineRunJob) && (Guid)j.Args[0] == run.Id), Arg.Any<EnqueuedState>());
    }
    [TestMethod]
    [DataRow(PipelineStatus.Completed)]
    [DataRow(PipelineStatus.Failed)]
    [DataRow(PipelineStatus.Cancelled)]
    public async Task Terminal_run_jobs_do_not_dispatch_more_work(PipelineStatus status)
    {
        using var provider = Services();
        var runtime = provider.GetRequiredService<IPipelineRuntime>();
        var run = await runtime.EnqueueAsync(Samples.Request());
        await provider.GetRequiredService<IPipelineStore>().TryUpdateAsync(run with { Status = status, Revision = 1 }, 0);
        _client.ClearReceivedCalls();
        using var scope = provider.CreateScope();
        await scope.ServiceProvider.GetRequiredService<PipelineRunJob>().ExecuteAsync(run.Id, run.Title, false, default);
        await scope.ServiceProvider.GetRequiredService<PipelineStepJob>().ExecuteAsync(run.Id, run.Title, "job", "step", 1, default);
        _client.ReceivedCalls().Should().BeEmpty();
    }

    [TestMethod]
    public async Task Retry_remains_accepted_when_dispatch_fails()
    {
        using var provider = Services();
        var runtime = provider.GetRequiredService<IPipelineRuntime>();
        var run = await runtime.EnqueueAsync(Samples.Request());
        await provider.GetRequiredService<IPipelineStore>().TryUpdateAsync(run with { Status = PipelineStatus.Failed, Revision = 1 }, 0);
        _client.Create(Arg.Any<Job>(), Arg.Any<IState>()).Returns(_ => throw new InvalidOperationException("offline"));
        (await runtime.RetryAsync(run.Id)).Should().BeTrue();
        (await runtime.GetRunAsync(run.Id))!.Status.Should().Be(PipelineStatus.Running);
    }

    [TestMethod]
    public async Task Compatibility_signatures_coordinate_existing_run()
    {
        using var provider = Services();
        var run = await provider.GetRequiredService<IPipelineRuntime>().EnqueueAsync(Samples.Request());
        _client.ClearReceivedCalls();
        using var scope = provider.CreateScope();
        var job = scope.ServiceProvider.GetRequiredService<PipelineRunJob>();
        await job.ExecuteAsync(run.Id, false, default);
        await job.ExecuteAsync(run.Id, run.Title, "ignored", "ignored", false, default);
        _client.Received(2).Create(Arg.Is<Job>(j => j.Type == typeof(PipelineStepJob)), Arg.Any<EnqueuedState>());
    }
    private ServiceProvider Services()
    {
        var services = new ServiceCollection().AddLogging();
        services.AddPipeline(options => options.UseHangfire());
        services.AddSingleton(_client);
        var registration = Substitute.For<IPipelineDefinitionRegistration>();
        registration.DefinitionId.Returns("test"); registration.DefinitionVersion.Returns(2);
        registration.Restore(Arg.Any<PipelineExecutionSpecification>()).Returns(Samples.Plan());
        services.AddSingleton(registration);
        var step = Substitute.For<ITestStep>();
        step.Produce(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns("output");
        services.AddSingleton(step);
        return services.BuildServiceProvider();
    }
}



