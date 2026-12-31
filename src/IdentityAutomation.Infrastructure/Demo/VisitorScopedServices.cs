using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Domain.Audit;
using IdentityAutomation.Domain.Lifecycle;
using IdentityAutomation.Domain.Users;

namespace IdentityAutomation.Infrastructure.Demo;

public interface IDemoVisitorIdAccessor
{
    string VisitorId { get; }
}

public sealed class DefaultDemoVisitorAccessor : IDemoVisitorIdAccessor
{
    public string VisitorId => "local";
}

public sealed class VisitorIdentityDirectory : IIdentityDirectory
{
    private readonly IIdentityDirectory _inner;

    public VisitorIdentityDirectory(DemoVisitorStore store, IDemoVisitorIdAccessor visitor)
    {
        _inner = store.GetOrCreate(visitor.VisitorId).Directory;
    }

    public Task<IReadOnlyList<DirectoryUser>> ListUsersAsync(CancellationToken cancellationToken = default) =>
        _inner.ListUsersAsync(cancellationToken);

    public Task<DirectoryUser?> GetUserAsync(string userId, CancellationToken cancellationToken = default) =>
        _inner.GetUserAsync(userId, cancellationToken);

    public Task<DirectoryUser> CreateUserAsync(CreateDirectoryUserRequest request, CancellationToken cancellationToken = default) =>
        _inner.CreateUserAsync(request, cancellationToken);

    public Task UpdateUserAsync(UpdateDirectoryUserRequest request, CancellationToken cancellationToken = default) =>
        _inner.UpdateUserAsync(request, cancellationToken);

    public Task DisableAccountAsync(string userId, CancellationToken cancellationToken = default) =>
        _inner.DisableAccountAsync(userId, cancellationToken);

    public Task RevokeSignInSessionsAsync(string userId, CancellationToken cancellationToken = default) =>
        _inner.RevokeSignInSessionsAsync(userId, cancellationToken);

    public Task AddGroupMemberAsync(string userId, string groupId, CancellationToken cancellationToken = default) =>
        _inner.AddGroupMemberAsync(userId, groupId, cancellationToken);

    public Task RemoveGroupMemberAsync(string userId, string groupId, CancellationToken cancellationToken = default) =>
        _inner.RemoveGroupMemberAsync(userId, groupId, cancellationToken);

    public Task AssignLicenseAsync(string userId, string skuId, CancellationToken cancellationToken = default) =>
        _inner.AssignLicenseAsync(userId, skuId, cancellationToken);

    public Task RemoveLicenseAsync(string userId, string skuId, CancellationToken cancellationToken = default) =>
        _inner.RemoveLicenseAsync(userId, skuId, cancellationToken);

    public Task<IReadOnlyList<DirectoryGroup>> ListGroupsAsync(CancellationToken cancellationToken = default) =>
        _inner.ListGroupsAsync(cancellationToken);

    public Task<IReadOnlyList<LicenseSku>> ListLicensesAsync(CancellationToken cancellationToken = default) =>
        _inner.ListLicensesAsync(cancellationToken);
}

public sealed class VisitorAuditLog : IAuditLog
{
    private readonly IAuditLog _inner;

    public VisitorAuditLog(DemoVisitorStore store, IDemoVisitorIdAccessor visitor)
    {
        _inner = store.GetOrCreate(visitor.VisitorId).Audit;
    }

    public Task AppendAsync(AuditRecord record, CancellationToken cancellationToken = default) =>
        _inner.AppendAsync(record, cancellationToken);

    public Task<IReadOnlyList<AuditRecord>> QueryAsync(AuditQuery query, CancellationToken cancellationToken = default) =>
        _inner.QueryAsync(query, cancellationToken);
}

public sealed class VisitorLifecycleStore : ILifecycleStore
{
    private readonly ILifecycleStore _inner;

    public VisitorLifecycleStore(DemoVisitorStore store, IDemoVisitorIdAccessor visitor)
    {
        _inner = store.GetOrCreate(visitor.VisitorId).Runs;
    }

    public Task SaveAsync(LifecycleRun run, CancellationToken cancellationToken = default) =>
        _inner.SaveAsync(run, cancellationToken);

    public Task<LifecycleRun?> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        _inner.GetAsync(id, cancellationToken);

    public Task<IReadOnlyList<LifecycleRun>> ListRecentAsync(int take = 50, CancellationToken cancellationToken = default) =>
        _inner.ListRecentAsync(take, cancellationToken);
}
