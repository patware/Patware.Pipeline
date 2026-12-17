using Pipeline.Core;
using Pipeline.Runtime;
using Pipeline.Web.Pipelines.Actions;

namespace Pipeline.Web.Pipelines;

public sealed record AssignLineInput(string Upn, ulong PhoneNumber);

public sealed record AssignLineEmployeeSettings(string CallingPolicy, string PhoneSystemLicense);

public class AssignLineEmployeeDefinition(IPipelineBuilderFactory builders, IPipelineRuntime runtime)
    : PipelineWorkflow<AssignLineInput, AssignLineEmployeeSettings>(builders, runtime)
{
    public override PipelineDefinition Definition { get; } = new("AssignLineOrgEmployee", "Assign employee phone line", 2);

    protected override void ValidateInput(AssignLineInput input) => ArgumentException.ThrowIfNullOrWhiteSpace(input.Upn);

    protected override string GetTitle(AssignLineInput input) => $"Assign phone number {input.PhoneNumber} to {input.Upn}";

    protected override AssignLineEmployeeSettings CreateSettings(AssignLineInput input)
        => new("Precinct All Users Policy", "MCOEV");

    protected override void Configure(IPipelineBuilder pipeline, AssignLineInput input, AssignLineEmployeeSettings settings)
        => ConfigureEmployee(pipeline, input, settings, scheduleFirstCheck: true);

    protected static void ConfigureEmployee(IPipelineBuilder pipeline, AssignLineInput input,
        AssignLineEmployeeSettings settings, bool scheduleFirstCheck)
    {
        var prepJob = pipeline.AddJob("prepJob");
        var preparationStep = prepJob.Step<PrepareEmployee>("prepare-employee")
            .Produces((step, ct) => step.ExecuteAsync(input.Upn, ct));

        var waitForSyncJob = pipeline.AddJob("wait-for-directory-sync")
            .After(prepJob)
            .When(preparationStep, result => result.RequiresDirectorySync);

        var poll = waitForSyncJob.Poll<CheckPhoneSystemLicense>("check-phone-system-license");
        if (scheduleFirstCheck)
        {
            poll.NotBefore(preparationStep, result => result.FirstCheckAt);
        }

        poll
            .Check((step, ct) => step.ExecuteAsync(input.Upn, settings.PhoneSystemLicense, ct),
                every: TimeSpan.FromMinutes(1), timeout: TimeSpan.FromMinutes(30));

        pipeline.AddJob("assign-line")
            .After(waitForSyncJob, allowConditionSkipped: true)
            .Step<AssignPhoneNumber>("assign-phone-number")
            .Execute((step, ct) => step.ExecuteAsync(input.Upn, input.PhoneNumber, ct))
            .Step<AssignCallingPolicy>("assign-calling-policy")
            .Execute((step, ct) => step.ExecuteAsync(input.Upn, settings.CallingPolicy, ct))
            .Poll<CheckEnterpriseVoiceEnabled>("check-enterprise-voice")
            .Check((step, ct) => step.ExecuteAsync(input.Upn, ct),
                every: TimeSpan.FromSeconds(5), timeout: TimeSpan.FromMinutes(10));
    }
}

/// <summary>Restores runs submitted before the initial poll was scheduled.</summary>
public sealed class AssignLineEmployeeDefinitionV1(IPipelineBuilderFactory builders, IPipelineRuntime runtime)
    : AssignLineEmployeeDefinition(builders, runtime)
{
    public override PipelineDefinition Definition { get; } = new("AssignLineOrgEmployee", "Assign employee phone line", 1);

    protected override void Configure(IPipelineBuilder pipeline, AssignLineInput input, AssignLineEmployeeSettings settings)
        => ConfigureEmployee(pipeline, input, settings, scheduleFirstCheck: false);
}
