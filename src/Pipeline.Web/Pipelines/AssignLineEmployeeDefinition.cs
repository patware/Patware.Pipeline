using Pipeline.Core;
using Pipeline.Runtime;
using Pipeline.Web.Pipelines.Actions;

namespace Pipeline.Web.Pipelines;

public sealed record AssignLineInput(string Upn, ulong PhoneNumber);

public sealed record AssignLineEmployeeSettings(string CallingPolicy, string PhoneSystemLicense);

public sealed class AssignLineEmployeeDefinition(IPipelineBuilderFactory builders, IPipelineRuntime runtime)
    : PipelineWorkflow<AssignLineInput, AssignLineEmployeeSettings>(builders, runtime)
{
    public override PipelineDefinition Definition { get; } = new("AssignLineOrgEmployee", "Assign employee phone line", 1);

    protected override void ValidateInput(AssignLineInput input) => ArgumentException.ThrowIfNullOrWhiteSpace(input.Upn);

    protected override string GetTitle(AssignLineInput input) => $"Assign phone number {input.PhoneNumber} to {input.Upn}";

    protected override AssignLineEmployeeSettings CreateSettings(AssignLineInput input)
        => new("Precinct All Users Policy", "MCOEV");

    protected override void Configure(IPipelineBuilder pipeline, AssignLineInput input, AssignLineEmployeeSettings settings)
    {
        var prepJob = pipeline.AddJob("prepJob");
        var preparationStep = prepJob.Step<PrepareEmployee>("prepare-employee")
            .Produces((step, ct) => step.ExecuteAsync(input.Upn, ct));

        var waitForSyncJob = pipeline.AddJob("wait-for-directory-sync")
            .After(prepJob)
            .When(preparationStep, result => result.RequiresDirectorySync);

        waitForSyncJob.Poll<CheckPhoneSystemLicense>("check-phone-system-license")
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
