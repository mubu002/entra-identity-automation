using System.Text;
using IdentityAutomation.Domain.Audit;

namespace IdentityAutomation.Application.Audit;

public static class AuditCsvFormatter
{
    public const string Header = "OccurredAtUtc,ActorName,ActorRole,Action,TargetId,TargetDisplayName,Result,Detail,CorrelationId";

    public static string Format(IEnumerable<AuditRecord> records)
    {
        var builder = new StringBuilder();
        builder.AppendLine(Header);
        foreach (var record in records)
        {
            builder.Append(Escape(record.OccurredAt.UtcDateTime.ToString("O"))).Append(',');
            builder.Append(Escape(record.ActorName)).Append(',');
            builder.Append(Escape(record.ActorRole)).Append(',');
            builder.Append(Escape(record.Action)).Append(',');
            builder.Append(Escape(record.TargetId)).Append(',');
            builder.Append(Escape(record.TargetDisplayName)).Append(',');
            builder.Append(Escape(record.Result)).Append(',');
            builder.Append(Escape(record.Detail)).Append(',');
            builder.Append(Escape(record.CorrelationId));
            builder.AppendLine();
        }

        return builder.ToString();
    }

    internal static string Escape(string? value)
    {
        var text = value ?? string.Empty;
        if (text.Length > 0 && text[0] is '=' or '+' or '-' or '@')
        {
            text = "'" + text;
        }

        if (text.Contains('"') || text.Contains(',') || text.Contains('\n') || text.Contains('\r'))
        {
            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }

        return text;
    }
}
