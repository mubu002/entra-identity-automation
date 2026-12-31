using FluentAssertions;
using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Application.Lifecycle;
using IdentityAutomation.Domain.Access;
using IdentityAutomation.Domain.Audit;
using IdentityAutomation.Domain.Identity;
using IdentityAutomation.Domain.Lifecycle;
using IdentityAutomation.Domain.Users;
using IdentityAutomation.Infrastructure.Directory;
using Microsoft.Extensions.Logging.Abstractions;

namespace IdentityAutomation.Tests.Application;

public sealed class LifecycleOrchestratorTests
{
    [Fact]
    public async Task Leaver_disables_account_revokes_sessions_and_removes_access()
    {
        var harness = Harness.Create();
        var target = (await harness.Directory.ListUsersAsync()).First(u => u.DisplayName == "Lars Berg");

        var run = await harness.Orchestrator.OffboardAsync(target.Id, harness.HrActor, "Last working day");

        run.Status.Should().Be(LifecycleStatus.Succeeded);
        run.Steps.Should().OnlyContain(s => s.Status == StepStatus.Succeeded);

        var updated = await harness.Directory.GetUserAsync(target.Id);
        updated!.AccountEnabled.Should().BeFalse();
        updated.SessionRevocationCount.Should().BeGreaterThan(0);
        updated.GroupIds.Should().BeEmpty();
        updated.LicenseSkuIds.Should().BeEmpty();

        var audit = await harness.Audit.QueryAsync(new AuditQuery(CorrelationId: run.Id.ToString("N")));
        audit.Should().Contain(a => a.Action == "DisableAccount" && a.Result == AuditResults.Success);
        audit.Should().Contain(a => a.Action == "RevokeSessions");
        audit.Should().Contain(a => a.Action == "RemoveGroups");
        audit.Should().Contain(a => a.Action == "RemoveLicenses");
        audit.Should().OnlyContain(a => a.ActorName == harness.HrActor.DisplayName);
    }

    [Fact]
    public async Task Joiner_creates_user_and_assigns_function_access()
    {
        var harness = Harness.Create();

        var run = await harness.Orchestrator.OnboardAsync(
            new JoinerRequest("Ada", "Lovelace", "ada.lovelace@nordlys.example", "Advisor", "Innovation Services", JobFunction.Employee),
            harness.HrActor);

        run.Status.Should().Be(LifecycleStatus.Succeeded);
        run.TemporaryPassword.Should().NotBeNullOrWhiteSpace();

        var created = await harness.Directory.GetUserAsync(run.TargetUserId);
        created.Should().NotBeNull();
        created!.AccountEnabled.Should().BeTrue();
        created.GroupIds.Should().Contain(AccessCatalog.AllEmployeesGroupId);
        created.LicenseSkuIds.Should().Contain(AccessCatalog.Microsoft365E3SkuId);
    }

    [Fact]
    public async Task Mover_reconciles_groups_when_function_changes()
    {
        var harness = Harness.Create();
        var target = (await harness.Directory.ListUsersAsync()).First(u => u.DisplayName == "Emil Hagen");

        var run = await harness.Orchestrator.MoveAsync(
            new MoverRequest(target.Id, "Finance Controller", "Finance", JobFunction.Finance, "Internal transfer"),
            harness.HrActor);

        run.Status.Should().Be(LifecycleStatus.Succeeded);
        var updated = await harness.Directory.GetUserAsync(target.Id);
        updated!.Function.Should().Be(JobFunction.Finance);
        updated.Department.Should().Be("Finance");
        updated.GroupIds.Should().Contain(AccessCatalog.FinanceGroupId);
        updated.GroupIds.Should().Contain(AccessCatalog.AllEmployeesGroupId);
    }

    [Fact]
    public async Task Mover_rejects_disabled_account()
    {
        var harness = Harness.Create();
        var target = (await harness.Directory.ListUsersAsync()).First(u => u.DisplayName == "Ole Strand");
        target.AccountEnabled.Should().BeFalse();

        var act = async () => await harness.Orchestrator.MoveAsync(
            new MoverRequest(target.Id, "Finance Controller", "Finance", JobFunction.Finance, "Should not restore access"),
            harness.HrActor);

        await act.Should().ThrowAsync<LifecycleException>().WithMessage("*disabled*");

        var unchanged = await harness.Directory.GetUserAsync(target.Id);
        unchanged!.AccountEnabled.Should().BeFalse();
        unchanged.Department.Should().Be(target.Department);
        unchanged.GroupIds.Should().BeEmpty();
        unchanged.LicenseSkuIds.Should().BeEmpty();
        unchanged.Function.Should().Be(target.Function);
    }

    [Fact]
    public async Task Mover_rejects_account_disabled_by_leaver_and_does_not_restore_access()
    {
        var harness = Harness.Create();
        var target = (await harness.Directory.ListUsersAsync()).First(u => u.DisplayName == "Emil Hagen");
        await harness.Orchestrator.OffboardAsync(target.Id, harness.HrActor, "Last working day");

        var act = async () => await harness.Orchestrator.MoveAsync(
            new MoverRequest(target.Id, "Advisor", "Innovation Services", JobFunction.Employee, "Tried to move a leaver"),
            harness.HrActor);

        await act.Should().ThrowAsync<LifecycleException>().WithMessage("*disabled*");
        var updated = await harness.Directory.GetUserAsync(target.Id);
        updated!.AccountEnabled.Should().BeFalse();
        updated.GroupIds.Should().BeEmpty();
        updated.LicenseSkuIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Joiner_rejects_duplicate_upn()
    {
        var harness = Harness.Create();
        var act = async () => await harness.Orchestrator.OnboardAsync(
            new JoinerRequest("Nora", "Vik", "nora.vik@nordlys.example", "Advisor", "Innovation Services", JobFunction.Employee),
            harness.HrActor);

        await act.Should().ThrowAsync<LifecycleException>().WithMessage("*already exists*");
    }

    [Fact]
    public async Task Offboard_rejects_unknown_user()
    {
        var harness = Harness.Create();
        var act = async () => await harness.Orchestrator.OffboardAsync("missing", harness.HrActor, null);
        await act.Should().ThrowAsync<LifecycleException>();
    }

    [Fact]
    public async Task Actor_cannot_offboard_themselves()
    {
        var harness = Harness.Create();
        var self = (await harness.Directory.ListUsersAsync()).First(u => u.Id == harness.HrActor.Id);
        var act = async () => await harness.Orchestrator.OffboardAsync(self.Id, harness.HrActor, null);
        await act.Should().ThrowAsync<LifecycleException>().WithMessage("*own account*");
    }

    [Fact]
    public async Task Leaver_runs_disable_then_revoke_then_groups_then_licences()
    {
        var inner = new MockGraphDirectory();
        var tracking = new TrackingDirectory(inner);
        var orchestrator = CreateOrchestrator(tracking, new InMemoryAuditLog(), new InMemoryLifecycleStore());
        var target = (await inner.ListUsersAsync()).First(u => u.DisplayName == "Lars Berg");

        await orchestrator.OffboardAsync(target.Id, new Actor("hr", "Henrik Dahl", AppRoles.HRManager), "Last day");

        tracking.Calls.Should().ContainInOrder(
            "DisableAccount",
            "RevokeSignInSessions",
            "RemoveGroupMember",
            "RemoveLicense");
        tracking.Calls.IndexOf("DisableAccount").Should().BeLessThan(tracking.Calls.IndexOf("RevokeSignInSessions"));
        tracking.Calls.IndexOf("RevokeSignInSessions").Should().BeLessThan(tracking.Calls.IndexOf("RemoveGroupMember"));
        tracking.Calls.LastIndexOf("RemoveGroupMember").Should().BeLessThan(tracking.Calls.IndexOf("RemoveLicense"));
    }

    [Fact]
    public async Task Leaver_continues_after_a_failed_step_and_marks_the_run_partial()
    {
        var inner = new MockGraphDirectory();
        var directory = new FailingRevokeDirectory(inner);
        var audit = new InMemoryAuditLog();
        var orchestrator = CreateOrchestrator(directory, audit, new InMemoryLifecycleStore());
        var target = (await inner.ListUsersAsync()).First(u => u.DisplayName == "Mats Lie");

        var run = await orchestrator.OffboardAsync(target.Id, new Actor("hr", "Henrik Dahl", AppRoles.HRManager), null);

        run.Status.Should().Be(LifecycleStatus.Partial);
        run.Steps.Single(s => s.Name == "DisableAccount").Status.Should().Be(StepStatus.Succeeded);
        run.Steps.Single(s => s.Name == "RevokeSessions").Status.Should().Be(StepStatus.Failed);
        run.Steps.Single(s => s.Name == "RemoveGroups").Status.Should().Be(StepStatus.Succeeded);
        run.Steps.Single(s => s.Name == "RemoveLicenses").Status.Should().Be(StepStatus.Succeeded);

        var updated = await inner.GetUserAsync(target.Id);
        updated!.AccountEnabled.Should().BeFalse();
        updated.GroupIds.Should().BeEmpty();
        updated.LicenseSkuIds.Should().BeEmpty();

        var records = await audit.QueryAsync(new AuditQuery(CorrelationId: run.Id.ToString("N")));
        records.Should().Contain(r => r.Action == "RevokeSessions" && r.Result == AuditResults.Failure);
        records.Should().Contain(r => r.Action == "RemoveLicenses" && r.Result == AuditResults.Success);
    }

    private static LifecycleOrchestrator CreateOrchestrator(
        IIdentityDirectory directory,
        IAuditLog audit,
        ILifecycleStore store) =>
        new(directory, audit, store, new FixedClock(), NullLogger<LifecycleOrchestrator>.Instance);

    private sealed class Harness
    {
        public required MockGraphDirectory Directory { get; init; }
        public required InMemoryAuditLog Audit { get; init; }
        public required LifecycleOrchestrator Orchestrator { get; init; }
        public Actor HrActor { get; } = new("aaaaaaaa-0001-0001-0001-000000000002", "Henrik Dahl", AppRoles.HRManager);

        public static Harness Create()
        {
            var directory = new MockGraphDirectory();
            var audit = new InMemoryAuditLog();
            var store = new InMemoryLifecycleStore();
            var orchestrator = new LifecycleOrchestrator(
                directory,
                audit,
                store,
                new FixedClock(),
                NullLogger<LifecycleOrchestrator>.Instance);

            return new Harness
            {
                Directory = directory,
                Audit = audit,
                Orchestrator = orchestrator
            };
        }
    }

    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow { get; } = new(2026, 4, 1, 8, 0, 0, TimeSpan.Zero);
    }

    private sealed class InMemoryAuditLog : IAuditLog
    {
        private readonly List<AuditRecord> _records = [];

        public Task AppendAsync(AuditRecord record, CancellationToken cancellationToken = default)
        {
            _records.Add(record);
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<AuditRecord>> QueryAsync(AuditQuery query, CancellationToken cancellationToken = default)
        {
            IEnumerable<AuditRecord> records = _records;
            if (!string.IsNullOrWhiteSpace(query.CorrelationId))
            {
                records = records.Where(r => r.CorrelationId == query.CorrelationId);
            }

            return Task.FromResult<IReadOnlyList<AuditRecord>>(records.ToList());
        }
    }

    private sealed class InMemoryLifecycleStore : ILifecycleStore
    {
        private readonly Dictionary<Guid, LifecycleRun> _runs = [];

        public Task SaveAsync(LifecycleRun run, CancellationToken cancellationToken = default)
        {
            _runs[run.Id] = run;
            return Task.CompletedTask;
        }

        public Task<LifecycleRun?> GetAsync(Guid id, CancellationToken cancellationToken = default)
        {
            _runs.TryGetValue(id, out var run);
            return Task.FromResult(run);
        }

        public Task<IReadOnlyList<LifecycleRun>> ListRecentAsync(int take = 50, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<LifecycleRun>>(_runs.Values.Take(take).ToList());
    }

    private sealed class TrackingDirectory : IIdentityDirectory
    {
        private readonly IIdentityDirectory _inner;
        public List<string> Calls { get; } = [];

        public TrackingDirectory(IIdentityDirectory inner) => _inner = inner;

        public Task<IReadOnlyList<DirectoryUser>> ListUsersAsync(CancellationToken cancellationToken = default) =>
            _inner.ListUsersAsync(cancellationToken);

        public Task<DirectoryUser?> GetUserAsync(string userId, CancellationToken cancellationToken = default) =>
            _inner.GetUserAsync(userId, cancellationToken);

        public Task<DirectoryUser> CreateUserAsync(CreateDirectoryUserRequest request, CancellationToken cancellationToken = default) =>
            _inner.CreateUserAsync(request, cancellationToken);

        public Task UpdateUserAsync(UpdateDirectoryUserRequest request, CancellationToken cancellationToken = default) =>
            _inner.UpdateUserAsync(request, cancellationToken);

        public Task DisableAccountAsync(string userId, CancellationToken cancellationToken = default)
        {
            Calls.Add("DisableAccount");
            return _inner.DisableAccountAsync(userId, cancellationToken);
        }

        public Task RevokeSignInSessionsAsync(string userId, CancellationToken cancellationToken = default)
        {
            Calls.Add("RevokeSignInSessions");
            return _inner.RevokeSignInSessionsAsync(userId, cancellationToken);
        }

        public Task AddGroupMemberAsync(string userId, string groupId, CancellationToken cancellationToken = default) =>
            _inner.AddGroupMemberAsync(userId, groupId, cancellationToken);

        public Task RemoveGroupMemberAsync(string userId, string groupId, CancellationToken cancellationToken = default)
        {
            Calls.Add("RemoveGroupMember");
            return _inner.RemoveGroupMemberAsync(userId, groupId, cancellationToken);
        }

        public Task AssignLicenseAsync(string userId, string skuId, CancellationToken cancellationToken = default) =>
            _inner.AssignLicenseAsync(userId, skuId, cancellationToken);

        public Task RemoveLicenseAsync(string userId, string skuId, CancellationToken cancellationToken = default)
        {
            Calls.Add("RemoveLicense");
            return _inner.RemoveLicenseAsync(userId, skuId, cancellationToken);
        }

        public Task<IReadOnlyList<DirectoryGroup>> ListGroupsAsync(CancellationToken cancellationToken = default) =>
            _inner.ListGroupsAsync(cancellationToken);

        public Task<IReadOnlyList<LicenseSku>> ListLicensesAsync(CancellationToken cancellationToken = default) =>
            _inner.ListLicensesAsync(cancellationToken);
    }

    private sealed class FailingRevokeDirectory : IIdentityDirectory
    {
        private readonly IIdentityDirectory _inner;

        public FailingRevokeDirectory(IIdentityDirectory inner) => _inner = inner;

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
            throw new InvalidOperationException("Revoke failed.");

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
}
