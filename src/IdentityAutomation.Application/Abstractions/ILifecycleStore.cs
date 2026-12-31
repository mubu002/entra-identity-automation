using IdentityAutomation.Domain.Lifecycle;

namespace IdentityAutomation.Application.Abstractions;

public interface ILifecycleStore
{
    Task SaveAsync(LifecycleRun run, CancellationToken cancellationToken = default);
    Task<LifecycleRun?> GetAsync(Guid id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<LifecycleRun>> ListRecentAsync(int take = 50, CancellationToken cancellationToken = default);
}
