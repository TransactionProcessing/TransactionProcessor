using System;
using NUnit.Framework;
using Shouldly;

namespace TransactionProcessor.IntegrationTests.Common;

public class ScenarioDatabaseCleanupTests
{
    private const String TestId = "79166d36-92a5-4849-b565-24c1b54424c6";
    private const String ResourceId = "af47e836-211b-a0ef-5f75-43e2eff2487f";

    [TestCase("TransactionProcessorReadModel-" + TestId + "-" + ResourceId, true)]
    [TestCase("SecurityService-" + TestId, true)]
    [TestCase("OtherServiceReadModel-" + TestId + "-" + ResourceId, true)]
    [TestCase("SecurityService", false)]
    [TestCase("SecurityService-00000000-0000-0000-0000-000000000001", false)]
    [TestCase("SecurityService-" + TestId + "-invalid", false)]
    [TestCase("SecurityService-" + TestId + "extra", false)]
    [TestCase("-" + TestId, false)]
    public void IsScenarioDatabase_MatchesOnlyScenarioCatalogs(String name, Boolean expected)
    {
        DockerHelper.IsScenarioDatabase(name, Guid.Parse(TestId)).ShouldBe(expected);
    }

    [Test]
    public void IsScenarioDatabase_EmptyTestId_DoesNotMatch()
    {
        DockerHelper.IsScenarioDatabase("SecurityService-00000000-0000-0000-0000-000000000000", Guid.Empty).ShouldBeFalse();
    }
}
