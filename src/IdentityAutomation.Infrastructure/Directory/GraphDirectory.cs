using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Domain.Access;
using IdentityAutomation.Domain.Users;
using Microsoft.Graph;
using Microsoft.Graph.Models;
using Microsoft.Graph.Models.ODataErrors;
using Microsoft.Graph.Users.Item.AssignLicense;

namespace IdentityAutomation.Infrastructure.Directory;

/// <summary>
/// Microsoft Graph SDK v5 implementation of <see cref="IIdentityDirectory"/>.
/// Requires an app registration with application permissions documented in the README.
/// </summary>
public sealed class GraphDirectory : IIdentityDirectory
{
    private readonly GraphServiceClient _graph;

    public GraphDirectory(GraphServiceClient graph)
    {
        _graph = graph;
    }

    public async Task<IReadOnlyList<DirectoryUser>> ListUsersAsync(CancellationToken cancellationToken = default)
    {
        var response = await _graph.Users.GetAsync(config =>
        {
            config.QueryParameters.Select = ["id", "displayName", "givenName", "surname", "userPrincipalName", "mail", "jobTitle", "department", "accountEnabled"];
            config.QueryParameters.Top = 999;
        }, cancellationToken);

        var users = new List<DirectoryUser>();
        foreach (var graphUser in response?.Value ?? [])
        {
            users.Add(await MapAsync(graphUser, cancellationToken));
        }

        return users.OrderBy(u => u.DisplayName, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public async Task<DirectoryUser?> GetUserAsync(string userId, CancellationToken cancellationToken = default)
    {
        try
        {
            var graphUser = await _graph.Users[userId].GetAsync(config =>
            {
                config.QueryParameters.Select = ["id", "displayName", "givenName", "surname", "userPrincipalName", "mail", "jobTitle", "department", "accountEnabled"];
            }, cancellationToken);

            return graphUser is null ? null : await MapAsync(graphUser, cancellationToken);
        }
        catch (ODataError error) when (error.ResponseStatusCode == 404)
        {
            return null;
        }
    }

    public async Task<DirectoryUser> CreateUserAsync(CreateDirectoryUserRequest request, CancellationToken cancellationToken = default)
    {
        var mailNickname = request.UserPrincipalName.Split('@')[0];
        var created = await _graph.Users.PostAsync(new User
        {
            AccountEnabled = true,
            DisplayName = $"{request.GivenName} {request.Surname}",
            GivenName = request.GivenName,
            Surname = request.Surname,
            MailNickname = mailNickname,
            UserPrincipalName = request.UserPrincipalName,
            JobTitle = request.JobTitle,
            Department = request.Department,
            UsageLocation = "NO",
            PasswordProfile = new PasswordProfile
            {
                ForceChangePasswordNextSignIn = true,
                Password = request.TemporaryPassword
            }
        }, cancellationToken: cancellationToken);

        if (created?.Id is null)
        {
            throw new InvalidOperationException("Microsoft Graph did not return the created user.");
        }

        return (await GetUserAsync(created.Id, cancellationToken))!;
    }

    public async Task UpdateUserAsync(UpdateDirectoryUserRequest request, CancellationToken cancellationToken = default)
    {
        await _graph.Users[request.UserId].PatchAsync(new User
        {
            JobTitle = request.JobTitle,
            Department = request.Department
        }, cancellationToken: cancellationToken);
    }

    public Task DisableAccountAsync(string userId, CancellationToken cancellationToken = default) =>
        _graph.Users[userId].PatchAsync(new User { AccountEnabled = false }, cancellationToken: cancellationToken);

    public async Task RevokeSignInSessionsAsync(string userId, CancellationToken cancellationToken = default)
    {
        await _graph.Users[userId].RevokeSignInSessions.PostAsRevokeSignInSessionsPostResponseAsync(cancellationToken: cancellationToken);
    }

    public async Task AddGroupMemberAsync(string userId, string groupId, CancellationToken cancellationToken = default)
    {
        try
        {
            await _graph.Groups[groupId].Members.Ref.PostAsync(new ReferenceCreate
            {
                OdataId = $"https://graph.microsoft.com/v1.0/directoryObjects/{userId}"
            }, cancellationToken: cancellationToken);
        }
        catch (ODataError error) when (IsAlreadyExists(error))
        {
            // Idempotent: membership already present.
        }
    }

    public async Task RemoveGroupMemberAsync(string userId, string groupId, CancellationToken cancellationToken = default)
    {
        try
        {
            await _graph.Groups[groupId].Members[userId].Ref.DeleteAsync(cancellationToken: cancellationToken);
        }
        catch (ODataError error) when (error.ResponseStatusCode == 404)
        {
            // Idempotent: already removed.
        }
    }

    public async Task AssignLicenseAsync(string userId, string skuId, CancellationToken cancellationToken = default)
    {
        await _graph.Users[userId].AssignLicense.PostAsync(new AssignLicensePostRequestBody
        {
            AddLicenses = [new AssignedLicense { SkuId = Guid.Parse(skuId) }],
            RemoveLicenses = []
        }, cancellationToken: cancellationToken);
    }

    public async Task RemoveLicenseAsync(string userId, string skuId, CancellationToken cancellationToken = default)
    {
        await _graph.Users[userId].AssignLicense.PostAsync(new AssignLicensePostRequestBody
        {
            AddLicenses = [],
            RemoveLicenses = [Guid.Parse(skuId)]
        }, cancellationToken: cancellationToken);
    }

    public async Task<IReadOnlyList<DirectoryGroup>> ListGroupsAsync(CancellationToken cancellationToken = default)
    {
        var response = await _graph.Groups.GetAsync(config =>
        {
            config.QueryParameters.Select = ["id", "displayName", "description"];
            config.QueryParameters.Top = 100;
        }, cancellationToken);

        return (response?.Value ?? [])
            .Where(g => g.Id is not null)
            .Select(g => new DirectoryGroup
            {
                Id = g.Id!,
                DisplayName = g.DisplayName ?? g.Id!,
                Description = g.Description ?? string.Empty
            })
            .ToList();
    }

    public Task<IReadOnlyList<LicenseSku>> ListLicensesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(AccessCatalog.Licenses);

    private async Task<DirectoryUser> MapAsync(User graphUser, CancellationToken cancellationToken)
    {
        var id = graphUser.Id ?? throw new InvalidOperationException("Graph user is missing an id.");
        var user = new DirectoryUser
        {
            Id = id,
            UserPrincipalName = graphUser.UserPrincipalName ?? string.Empty,
            DisplayName = graphUser.DisplayName ?? graphUser.UserPrincipalName ?? id,
            GivenName = graphUser.GivenName ?? string.Empty,
            Surname = graphUser.Surname ?? string.Empty,
            JobTitle = graphUser.JobTitle ?? string.Empty,
            Department = graphUser.Department ?? string.Empty,
            Mail = graphUser.Mail ?? graphUser.UserPrincipalName ?? string.Empty,
            AccountEnabled = graphUser.AccountEnabled ?? false,
            Function = InferFunction(graphUser.Department)
        };

        var memberOf = await _graph.Users[id].MemberOf.GetAsync(cancellationToken: cancellationToken);
        foreach (var directoryObject in memberOf?.Value ?? [])
        {
            if (directoryObject.Id is not null && directoryObject is Group)
            {
                user.GroupIds.Add(directoryObject.Id);
            }
        }

        var licenses = await _graph.Users[id].LicenseDetails.GetAsync(cancellationToken: cancellationToken);
        foreach (var license in licenses?.Value ?? [])
        {
            if (license.SkuId is Guid sku)
            {
                user.LicenseSkuIds.Add(sku.ToString());
            }
        }

        return user;
    }

    private static JobFunction InferFunction(string? department) => department?.Trim().ToLowerInvariant() switch
    {
        "hr" or "human resources" => JobFunction.HumanResources,
        "it" or "it operations" => JobFunction.InformationTechnology,
        "finance" => JobFunction.Finance,
        "communications" => JobFunction.Communications,
        _ => JobFunction.Employee
    };

    private static bool IsAlreadyExists(ODataError error) =>
        error.ResponseStatusCode == 400 &&
        (error.Error?.Message?.Contains("already exist", StringComparison.OrdinalIgnoreCase) ?? false);
}
