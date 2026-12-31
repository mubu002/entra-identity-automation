using FluentAssertions;
using IdentityAutomation.Domain.Access;
using IdentityAutomation.Domain.Users;

namespace IdentityAutomation.Tests.Domain;

public sealed class AccessCatalogTests
{
    [Theory]
    [InlineData(JobFunction.Employee, AccessCatalog.AllEmployeesGroupId)]
    [InlineData(JobFunction.HumanResources, AccessCatalog.HumanResourcesGroupId)]
    [InlineData(JobFunction.InformationTechnology, AccessCatalog.InformationTechnologyGroupId)]
    [InlineData(JobFunction.Finance, AccessCatalog.FinanceGroupId)]
    [InlineData(JobFunction.Communications, AccessCatalog.CommunicationsGroupId)]
    public void For_includes_baseline_and_function_group(JobFunction function, string expectedGroup)
    {
        var package = AccessCatalog.For(function);

        package.GroupIds.Should().Contain(AccessCatalog.AllEmployeesGroupId);
        package.GroupIds.Should().Contain(expectedGroup);
        package.GroupIds.Should().NotContain(AccessCatalog.PrivilegedAccessGroupId);
    }

    [Fact]
    public void Information_technology_receives_e5_others_receive_e3()
    {
        AccessCatalog.For(JobFunction.InformationTechnology).LicenseSkuIds
            .Should().Equal(AccessCatalog.Microsoft365E5SkuId);

        AccessCatalog.For(JobFunction.Employee).LicenseSkuIds
            .Should().Equal(AccessCatalog.Microsoft365E3SkuId);
    }
}
