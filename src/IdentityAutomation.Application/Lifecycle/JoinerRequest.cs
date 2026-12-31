using IdentityAutomation.Domain.Users;

namespace IdentityAutomation.Application.Lifecycle;

public sealed record JoinerRequest(
    string GivenName,
    string Surname,
    string UserPrincipalName,
    string JobTitle,
    string Department,
    JobFunction Function);
