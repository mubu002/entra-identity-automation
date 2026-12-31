namespace IdentityAutomation.Domain.Lifecycle;

public sealed class LifecycleRun
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required LifecycleKind Kind { get; init; }
    public required string TargetUserId { get; set; }
    public required string TargetDisplayName { get; set; }
    public required string ActorId { get; init; }
    public required string ActorName { get; init; }
    public required string ActorRole { get; init; }
    public string? Reason { get; init; }
    public LifecycleStatus Status { get; set; } = LifecycleStatus.Pending;
    public DateTimeOffset StartedAt { get; init; }
    public DateTimeOffset? CompletedAt { get; set; }
    public string? TemporaryPassword { get; set; }
    public List<LifecycleStep> Steps { get; init; } = [];
}
