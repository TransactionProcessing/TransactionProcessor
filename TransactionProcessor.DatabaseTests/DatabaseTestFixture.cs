using NLog;
using TransactionProcessing.Shared.IntegrationTesting;
using TransactionProcessing.Shared.IntegrationTesting.Docker;
using TransactionProcessing.Shared.Logger;
using Logger = TransactionProcessing.Shared.Logger.Logger;

namespace TransactionProcessor.DatabaseTests
{
    public sealed class DatabaseTestFixture : IAsyncLifetime
    {
        private readonly NewDockerHelper dockerHelper;

        public DatabaseTestFixture()
        {
            Logger.Initialise(new TransactionProcessing.Shared.Logger.NullLogger());

            this.dockerHelper = new TestDockerHelper
            {
                Logger = this.CreateLogger(),
                SqlCredentials = BaseTest.SqlCredentials,
                RequiredDockerServices = DockerServices.SqlServer
            };
        }

        public async ValueTask InitializeAsync()
        {
            await this.dockerHelper.StartContainersForScenarioRun("database-tests", DockerServices.SqlServer, CancellationToken.None);
        }

        public async ValueTask DisposeAsync()
        {
            await this.dockerHelper.StopContainersForScenarioRun(DockerServices.SqlServer);
        }

        public string GetLocalConnectionString(string databaseName)
        {
            int? databaseHostPort = this.dockerHelper.GetHostPort(ContainerType.SqlServer);

            return $"server=127.0.0.1,{databaseHostPort};database={databaseName};user id={BaseTest.SqlCredentials.usename};password={BaseTest.SqlCredentials.password};Encrypt=false";
        }

        private NlogLogger CreateLogger()
        {
            NlogLogger logger = new();
            logger.Initialise(LogManager.GetLogger("Specflow"), "Specflow");
            LogManager.Setup().SetupLogFactory(setup =>
                setup.AddCallSiteHiddenAssembly(typeof(NlogLogger).Assembly));
            return logger;
        }
    }

    public class TestDockerHelper : NewDockerHelper
    {
        public override Task CreateSubscriptions(CancellationToken cancellationToken)
        {
            return Task.CompletedTask;
        }

        public override void SetupContainerNames() {
            base.SetupContainerNames();
            this.ContainerNames[ContainerType.SqlServer] = "sqlserver_database_tests";
        }
    }

}
