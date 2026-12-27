using System;
using NUnit.Framework;

namespace TransactionProcessor.IntegrationTests.Common;

public class ScenarioEstateNameTests
{
    [Test]
    public void AppendsOneDashlessGuidPerScenario()
    {
        TestingContext first = new TestingContext();
        TestingContext second = new TestingContext();
        String firstName = first.GetCreatedEstateName("Test Estate 1");
        String secondName = second.GetCreatedEstateName("Test Estate 1");
        String suffix = firstName.Substring("Test Estate 1 ".Length);

        Assert.That(firstName, Does.StartWith("Test Estate 1 "));
        Assert.That(Guid.TryParseExact(suffix, "N", out _), Is.True);
        Assert.That(first.GetCreatedEstateName("Test Estate 2"), Is.EqualTo($"Test Estate 2 {suffix}"));
        Assert.That(secondName, Is.Not.EqualTo(firstName));
    }

    [Test]
    public void ResolvesEstateNamesInExpectedResponseMessages()
    {
        TestingContext context = new TestingContext();
        context.AddEstateDetails(Guid.NewGuid(), "Test Estate 1", "reference");

        Assert.That(context.GetExpectedResponseMessage("Invalid merchant for estate [Test Estate 1]"),
            Is.EqualTo($"Invalid merchant for estate [{context.GetCreatedEstateName("Test Estate 1" )}]"));
        Assert.That(context.GetExpectedResponseMessage("Invalid merchant for estate [Other Estate]"),
            Is.EqualTo("Invalid merchant for estate [Other Estate]"));
    }
}
