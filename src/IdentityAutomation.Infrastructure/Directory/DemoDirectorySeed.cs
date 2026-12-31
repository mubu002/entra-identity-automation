using IdentityAutomation.Domain.Access;
using IdentityAutomation.Domain.Users;

namespace IdentityAutomation.Infrastructure.Directory;

public static class DemoDirectorySeed
{
    public const string Domain = "nordlys.example";

    public static IReadOnlyList<DirectoryUser> CreateUsers()
    {
        return
        [
            User("aaaaaaaa-0001-0001-0001-000000000001", "Sigrid", "Haugen", "IT Operations Lead", "IT", JobFunction.InformationTechnology, privileged: true),
            User("aaaaaaaa-0001-0001-0001-000000000002", "Henrik", "Dahl", "HR Business Partner", "HR", JobFunction.HumanResources),
            User("aaaaaaaa-0001-0001-0001-000000000003", "Nora", "Vik", "Advisor", "Innovation Services", JobFunction.Employee),
            User("aaaaaaaa-0001-0001-0001-000000000004", "Lars", "Berg", "Senior Advisor", "Regional Office West", JobFunction.Employee),
            User("aaaaaaaa-0001-0001-0001-000000000005", "Ingrid", "Solberg", "Finance Controller", "Finance", JobFunction.Finance),
            User("aaaaaaaa-0001-0001-0001-000000000006", "Mats", "Lie", "Communications Officer", "Communications", JobFunction.Communications),
            User("aaaaaaaa-0001-0001-0001-000000000007", "Thea", "Nilsen", "Service Desk Analyst", "IT", JobFunction.InformationTechnology),
            User("aaaaaaaa-0001-0001-0001-000000000008", "Emil", "Hagen", "Advisor", "Innovation Services", JobFunction.Employee),
            User("aaaaaaaa-0001-0001-0001-000000000009", "Kari", "Moen", "HR Coordinator", "HR", JobFunction.HumanResources),
            User("aaaaaaaa-0001-0001-0001-000000000010", "Jonas", "Aas", "Advisor", "Regional Office North", JobFunction.Employee),
            User("aaaaaaaa-0001-0001-0001-000000000011", "Marte", "Lund", "Payroll Specialist", "Finance", JobFunction.Finance),
            DisabledLeaver()
        ];
    }

    private static DirectoryUser User(
        string id,
        string givenName,
        string surname,
        string jobTitle,
        string department,
        JobFunction function,
        bool privileged = false)
    {
        var upn = $"{givenName.ToLowerInvariant()}.{surname.ToLowerInvariant()}@{Domain}";
        var user = new DirectoryUser
        {
            Id = id,
            UserPrincipalName = upn,
            DisplayName = $"{givenName} {surname}",
            GivenName = givenName,
            Surname = surname,
            JobTitle = jobTitle,
            Department = department,
            Mail = upn,
            AccountEnabled = true,
            Function = function
        };

        var package = AccessCatalog.For(function);
        foreach (var groupId in package.GroupIds)
        {
            user.GroupIds.Add(groupId);
        }

        foreach (var sku in package.LicenseSkuIds)
        {
            user.LicenseSkuIds.Add(sku);
        }

        if (privileged)
        {
            user.GroupIds.Add(AccessCatalog.PrivilegedAccessGroupId);
        }

        return user;
    }

    private static DirectoryUser DisabledLeaver()
    {
        var user = User(
            "aaaaaaaa-0001-0001-0001-000000000099",
            "Ole",
            "Strand",
            "Former Advisor",
            "Innovation Services",
            JobFunction.Employee);
        user.AccountEnabled = false;
        user.DisabledAt = DateTimeOffset.UtcNow.AddDays(-12);
        user.GroupIds.Clear();
        user.LicenseSkuIds.Clear();
        user.SessionRevocationCount = 1;
        return user;
    }
}
