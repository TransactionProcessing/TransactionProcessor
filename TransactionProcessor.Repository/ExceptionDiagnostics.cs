using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace TransactionProcessor.Repository;

public static class ExceptionDiagnostics
{
    private static readonly Regex Credential = new(
        @"(?i)\b(password|pwd|user\s*id|uid|access[_ -]?token|client[_ -]?secret|secret)\s*=\s*(?:""[^""]*""|'[^']*'|[^;,\s]+)",
        RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    private static readonly Regex Bearer = new(@"(?i)\bBearer\s+[^\s,;]+",
        RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    public static String Redact(String value)
    {
        String sanitized = Bearer.Replace(Credential.Replace(value, "$1=[REDACTED]"), "Bearer [REDACTED]");
        return sanitized.Length <= 4000 ? sanitized : sanitized[..4000] + " [truncated]";
    }

    public static String Describe(Exception exception)
    {
        var details = new List<String>();
        var stacks = new List<String>();
        void Add(Exception current)
        {
            if (current is AggregateException aggregate)
            {
                foreach (Exception inner in aggregate.Flatten().InnerExceptions) Add(inner);
                return;
            }

            details.Add($"{current.GetType().FullName}: {Redact(current.Message)}");
            if (!String.IsNullOrWhiteSpace(current.StackTrace))
                stacks.Add(Redact(current.StackTrace));
            if (current is SqlException sql)
                foreach (SqlError error in sql.Errors)
                    details.Add($"SQL {error.Number}, state {error.State}, class {error.Class}: {Redact(error.Message)}");
            if (current.InnerException != null) Add(current.InnerException);
        }

        Add(exception);
        if (stacks.Count > 0)
            details.Add($"Stack: {String.Join(" | ", stacks)}");
        return Redact(String.Join(" | ", details));
    }
}
