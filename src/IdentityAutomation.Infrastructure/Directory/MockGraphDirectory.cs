using System.Collections.Concurrent;
using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Domain.Access;
using IdentityAutomation.Domain.Users;

namespace IdentityAutomation.Infrastructure.Directory;

/// <summary>
/// In-memory stand-in for Microsoft Graph. Used when Directory:Mode is Mock.
/// </summary>
public sealed class MockGraphDirectory : IIdentityDirectory
{
    private readonly ConcurrentDictionary<string, DirectoryUser> _users = new(StringComparer.OrdinalIgnoreCase);
    private readonly IReadOnlyList<DirectoryGroup> _groups = AccessCatalog.Groups;
    private readonly IReadOnlyList<LicenseSku> _licenses = AccessCatalog.Licenses;

    public MockGraphDirectory()
    {
        foreach (var user in DemoDirectorySeed.CreateUsers())
        {
            _users[user.Id] = user;
        }
    }

    public Task<IReadOnlyList<DirectoryUser>> ListUsersAsync(CancellationToken cancellationToken = default)
    {
        IReadOnlyList<DirectoryUser> users = _users.Values
            .Select(u => u.Clone())
            .OrderBy(u => u.DisplayName, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return Task.FromResult(users);
    }

    public Task<DirectoryUser?> GetUserAsync(string userId, CancellationToken cancellationToken = default)
    {
        _users.TryGetValue(userId, out var user);
        return Task.FromResult(user?.Clone());
    }

    public Task<DirectoryUser> CreateUserAsync(CreateDirectoryUserRequest request, CancellationToken cancellationToken = default)
    {
        if (_users.Values.Any(u => string.Equals(u.UserPrincipalName, request.UserPrincipalName, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"User principal name '{request.UserPrincipalName}' is already in use.");
        }

        var user = new DirectoryUser
        {
            Id = Guid.NewGuid().ToString(),
            UserPrincipalName = request.UserPrincipalName,
            DisplayName = $"{request.GivenName} {request.Surname}",
            GivenName = request.GivenName,
            Surname = request.Surname,
            JobTitle = request.JobTitle,
            Department = request.Department,
            Mail = request.UserPrincipalName,
            AccountEnabled = true,
            Function = request.Function
        };

        if (!_users.TryAdd(user.Id, user))
        {
            throw new InvalidOperationException("Failed to create the directory user.");
        }

        return Task.FromResult(user.Clone());
    }

    public Task UpdateUserAsync(UpdateDirectoryUserRequest request, CancellationToken cancellationToken = default)
    {
        var user = Require(request.UserId);
        user.JobTitle = request.JobTitle;
        user.Department = request.Department;
        user.Function = request.Function;
        return Task.CompletedTask;
    }

    public Task DisableAccountAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = Require(userId);
        user.AccountEnabled = false;
        user.DisabledAt = DateTimeOffset.UtcNow;
        return Task.CompletedTask;
    }

    public Task RevokeSignInSessionsAsync(string userId, CancellationToken cancellationToken = default)
    {
        var user = Require(userId);
        user.SessionRevocationCount++;
        return Task.CompletedTask;
    }

    public Task AddGroupMemberAsync(string userId, string groupId, CancellationToken cancellationToken = default)
    {
        EnsureGroup(groupId);
        Require(userId).GroupIds.Add(groupId);
        return Task.CompletedTask;
    }

    public Task RemoveGroupMemberAsync(string userId, string groupId, CancellationToken cancellationToken = default)
    {
        Require(userId).GroupIds.Remove(groupId);
        return Task.CompletedTask;
    }

    public Task AssignLicenseAsync(string userId, string skuId, CancellationToken cancellationToken = default)
    {
        EnsureLicense(skuId);
        Require(userId).LicenseSkuIds.Add(skuId);
        return Task.CompletedTask;
    }

    public Task RemoveLicenseAsync(string userId, string skuId, CancellationToken cancellationToken = default)
    {
        Require(userId).LicenseSkuIds.Remove(skuId);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<DirectoryGroup>> ListGroupsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(_groups);

    public Task<IReadOnlyList<LicenseSku>> ListLicensesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(_licenses);

    private DirectoryUser Require(string userId)
    {
        if (!_users.TryGetValue(userId, out var user))
        {
            throw new InvalidOperationException($"User '{userId}' was not found.");
        }

        return user;
    }

    private void EnsureGroup(string groupId)
    {
        if (_groups.All(g => !string.Equals(g.Id, groupId, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"Group '{groupId}' was not found.");
        }
    }

    private void EnsureLicense(string skuId)
    {
        if (_licenses.All(l => !string.Equals(l.SkuId, skuId, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"Licence SKU '{skuId}' was not found.");
        }
    }
}
