using System;
using Shouldly;
using TransactionProcessor.Repository;
using Xunit;

namespace TransactionProcessor.Tests.Common;

public class ExceptionDiagnosticsTests
{
    [Fact]
    public void Redact_RemovesCredentialsAndBearerTokens()
    {
        String result = ExceptionDiagnostics.Redact(
            "Server=localhost;Password=\"two words\";User Id=admin; token Bearer abc.def");

        result.ShouldContain("Server=localhost");
        result.ShouldNotContain("two words");
        result.ShouldNotContain("admin");
        result.ShouldNotContain("abc.def");
    }

    [Fact]
    public void Describe_IncludesInnerExceptionDetails()
    {
        String result = ExceptionDiagnostics.Describe(
            new AggregateException(new InvalidOperationException("Migration failed", new Exception("SQL timeout"))));

        result.ShouldContain("Migration failed");
        result.ShouldContain("SQL timeout");
    }
}
