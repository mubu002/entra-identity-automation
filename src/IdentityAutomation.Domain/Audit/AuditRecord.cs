namespace IdentityAutomation.Domain.Audit;

/// <summary>
/// Append-only record of a lifecycle or directory action.
/// </summary>
public sealed class AuditRecord
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public required DateTimeOffset OccurredAt { get; init; }
    public required string ActorId { get; init; }
    public required string ActorName { get; init; }
    public required string ActorRole { get; init; }
    public required string Action { get; init; }
    public required string TargetId { get; init; }
    public required string TargetDisplayName { get; init; }
    public required string Result { get; init; }
    public string? Detail { get; init; }
    public required string CorrelationId { get; init; }
}

public static class AuditResults
{
    public const string Success = "Success";
    public const string Failure = "Failure";
}
