using IdentityAutomation.Domain.Audit;

namespace IdentityAutomation.Application.Abstractions;

public sealed record AuditQuery(int Take = 200, string? TargetId = null, string? CorrelationId = null);

public interface IAuditLog
{
    Task AppendAsync(AuditRecord record, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AuditRecord>> QueryAsync(AuditQuery query, CancellationToken cancellationToken = default);
}
