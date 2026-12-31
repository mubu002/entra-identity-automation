using FluentAssertions;
using IdentityAutomation.Application.Abstractions;
using IdentityAutomation.Domain.Access;
using IdentityAutomation.Domain.Users;
using IdentityAutomation.Infrastructure.Directory;

namespace IdentityAutomation.Tests.Infrastructure;

public sealed class MockGraphDirectoryTests
{
    [Fact]
    public async Task Seed_contains_enabled_users_and_one_disabled_leaver()
    {
        var directory = new MockGraphDirectory();
        var users = await directory.ListUsersAsync();

        users.Should().HaveCountGreaterThan(8);
        users.Should().Contain(u => u.DisplayName == "Sigrid Haugen" && u.AccountEnabled);
        users.Should().Contain(u => u.DisplayName == "Ole Strand" && !u.AccountEnabled);
    }

    [Fact]
    public async Task Offboarding_primitives_disable_revoke_and_strip_access()
    {
        var directory = new MockGraphDirectory();
        var user = (await directory.ListUsersAsync()).First(u => u.DisplayName == "Lars Berg");

        await directory.DisableAccountAsync(user.Id);
        await directory.RevokeSignInSessionsAsync(user.Id);
        foreach (var groupId in user.GroupIds)
        {
            await directory.RemoveGroupMemberAsync(user.Id, groupId);
        }

        foreach (var sku in user.LicenseSkuIds)
        {
            await directory.RemoveLicenseAsync(user.Id, sku);
        }

        var updated = await directory.GetUserAsync(user.Id);
        updated.Should().NotBeNull();
        updated!.AccountEnabled.Should().BeFalse();
        updated.SessionRevocationCount.Should().Be(1);
        updated.GroupIds.Should().BeEmpty();
        updated.LicenseSkuIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Create_user_rejects_duplicate_upn()
    {
        var directory = new MockGraphDirectory();
        var request = new CreateDirectoryUserRequest(
            "Ada", "Lovelace", "ada.lovelace@nordlys.example", "Advisor", "IT", JobFunction.Employee, "TempPass1!");

        await directory.CreateUserAsync(request);
        var act = async () => await directory.CreateUserAsync(request);

        await act.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Created_user_can_receive_catalog_access()
    {
        var directory = new MockGraphDirectory();
        var created = await directory.CreateUserAsync(new CreateDirectoryUserRequest(
            "Ada", "Lovelace", "ada.lovelace@nordlys.example", "Advisor", "Innovation Services", JobFunction.Employee, "TempPass1!"));

        var package = AccessCatalog.For(JobFunction.Employee);
        foreach (var groupId in package.GroupIds)
        {
            await directory.AddGroupMemberAsync(created.Id, groupId);
        }

        foreach (var sku in package.LicenseSkuIds)
        {
            await directory.AssignLicenseAsync(created.Id, sku);
        }

        var loaded = await directory.GetUserAsync(created.Id);
        loaded!.GroupIds.Should().BeEquivalentTo(package.GroupIds);
        loaded.LicenseSkuIds.Should().BeEquivalentTo(package.LicenseSkuIds);
    }
}
