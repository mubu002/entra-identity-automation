using IdentityAutomation.Domain.Users;

namespace IdentityAutomation.Application.Lifecycle;

public sealed record MoverRequest(
    string UserId,
    string JobTitle,
    string Department,
    JobFunction Function,
    string? Reason);
