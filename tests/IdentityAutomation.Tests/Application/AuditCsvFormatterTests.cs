using FluentAssertions;
using IdentityAutomation.Application.Audit;
using IdentityAutomation.Domain.Audit;

namespace IdentityAutomation.Tests.Application;

public sealed class AuditCsvFormatterTests
{
    [Fact]
    public void Format_writes_header_and_escapes_formula_and_commas()
    {
        var csv = AuditCsvFormatter.Format(
        [
            new AuditRecord
            {
                OccurredAt = new DateTimeOffset(2026, 4, 1, 8, 0, 0, TimeSpan.Zero),
                ActorId = "hr",
                ActorName = "Henrik Dahl",
                ActorRole = "HRManager",
                Action = "DisableAccount",
                TargetId = "user-1",
                TargetDisplayName = "Lars, Berg",
                Result = AuditResults.Success,
                Detail = "=cmd",
                CorrelationId = "abc"
            }
        ]);

        csv.Should().StartWith(AuditCsvFormatter.Header);
        csv.Should().Contain("\"Lars, Berg\"");
        csv.Should().Contain("'=cmd");
    }
}
