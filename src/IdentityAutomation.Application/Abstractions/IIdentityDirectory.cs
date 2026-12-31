using IdentityAutomation.Domain.Users;

namespace IdentityAutomation.Application.Abstractions;

public sealed record CreateDirectoryUserRequest(
    string GivenName,
    string Surname,
    string UserPrincipalName,
    string JobTitle,
    string Department,
    JobFunction Function,
    string TemporaryPassword);

public sealed record UpdateDirectoryUserRequest(
    string UserId,
    string JobTitle,
    string Department,
    JobFunction Function);

public interface IIdentityDirectory
{
    Task<IReadOnlyList<DirectoryUser>> ListUsersAsync(CancellationToken cancellationToken = default);
    Task<DirectoryUser?> GetUserAsync(string userId, CancellationToken cancellationToken = default);
    Task<DirectoryUser> CreateUserAsync(CreateDirectoryUserRequest request, CancellationToken cancellationToken = default);
    Task UpdateUserAsync(UpdateDirectoryUserRequest request, CancellationToken cancellationToken = default);
    Task DisableAccountAsync(string userId, CancellationToken cancellationToken = default);
    Task RevokeSignInSessionsAsync(string userId, CancellationToken cancellationToken = default);
    Task AddGroupMemberAsync(string userId, string groupId, CancellationToken cancellationToken = default);
    Task RemoveGroupMemberAsync(string userId, string groupId, CancellationToken cancellationToken = default);
    Task AssignLicenseAsync(string userId, string skuId, CancellationToken cancellationToken = default);
    Task RemoveLicenseAsync(string userId, string skuId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DirectoryGroup>> ListGroupsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<LicenseSku>> ListLicensesAsync(CancellationToken cancellationToken = default);
}
