namespace IdentityAutomation.Domain.Lifecycle;

public sealed class LifecycleStep
{
    public required string Name { get; init; }
    public required string Description { get; init; }
    public StepStatus Status { get; set; } = StepStatus.Pending;
    public string? Detail { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}
