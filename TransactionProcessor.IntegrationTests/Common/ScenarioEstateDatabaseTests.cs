using System;
using NUnit.Framework;

namespace TransactionProcessor.IntegrationTests.Common;

public class ScenarioEstateDatabaseTests
{
    [Test]
    public void MatchesOnlyEstateDatabasesOwnedByTheScenario()
    {
        Guid scenario = Guid.NewGuid();
        Guid otherScenario = Guid.NewGuid();
        Guid estate = Guid.NewGuid();

        Assert.That(DockerHelper.IsScenarioEstateDatabase($"TransactionProcessorReadModel-{scenario}-{estate}", scenario), Is.True);
        Assert.That(DockerHelper.IsScenarioEstateDatabase($"TransactionProcessorReadModel-{otherScenario}-{estate}", scenario), Is.False);
        Assert.That(DockerHelper.IsScenarioEstateDatabase($"TransactionProcessorReadModel-{scenario}", scenario), Is.False);
        Assert.That(DockerHelper.IsScenarioEstateDatabase($"TransactionProcessorReadModel-{scenario}-invalid", scenario), Is.False);
        Assert.That(DockerHelper.IsScenarioEstateDatabase($"TransactionProcessorReadModel-{scenario}-{estate}-extra", scenario), Is.False);
        Assert.That(DockerHelper.IsScenarioEstateDatabase($"TransactionProcessorReadModel-{Guid.Empty}-{estate}", Guid.Empty), Is.False);
    }
}
