using IdentityAutomation.Application.Abstractions;

namespace IdentityAutomation.Infrastructure.Time;

public sealed class SystemClock : IClock
{
    public DateTimeOffset UtcNow => DateTimeOffset.UtcNow;
}
