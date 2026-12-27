using System;

namespace TransactionProcessor.IntegrationTests.Common
{
    using System.Threading;
    using System.Threading.Tasks;
    using global::TransactionProcessing.Shared.IntegrationTesting;
    using global::TransactionProcessing.Shared.Logger;
    using NLog;
    using Reqnroll;

    [Binding]
    [Scope(Tag = "base")]
    public class GenericSteps
    {
        private readonly ScenarioContext ScenarioContext;

        private readonly TestingContext TestingContext;

        public GenericSteps(ScenarioContext scenarioContext,
                            TestingContext testingContext)
        {
            this.ScenarioContext = scenarioContext;
            this.TestingContext = testingContext;
        }

        [BeforeScenario]
        public async Task StartSystem()
        {
            // Initialise a logger
            String scenarioName = this.ScenarioContext.ScenarioInfo.Title.Replace(" ", "");
            NlogLogger logger = new();
            logger.Initialise(LogManager.GetLogger(scenarioName), scenarioName);
            LogManager.Setup().SetupLogFactory(setup =>
                setup.AddCallSiteHiddenAssembly(typeof(NlogLogger).Assembly));

            DockerServices dockerServices = DockerServices.SqlServer | DockerServices.CallbackHandler | DockerServices.KurrentDb |
                                            DockerServices.FileProcessor | DockerServices.MessagingService | DockerServices.SecurityService |
                                            DockerServices.SqlServer | DockerServices.TestHost | DockerServices.TransactionProcessor |
                                            DockerServices.TransactionProcessorAcl | DockerServices.ConfigurationService | DockerServices.SubscriptionService;

            this.TestingContext.DockerHelper = new DockerHelper(Setup.Sql);
            this.TestingContext.DockerHelper.Logger = logger;
            this.TestingContext.Logger = logger;
            this.TestingContext.DockerHelper.RequiredDockerServices = dockerServices;
            this.TestingContext.Logger.LogInformation("About to Start Global Setup");

            await Setup.GlobalSetup(this.TestingContext.DockerHelper);

            //this.TestingContext.DockerHelper.SqlCredentials = Setup.SqlCredentials;
            
            this.TestingContext.DockerHelper.SetImageDetails(ContainerType.TransactionProcessor, ("transactionprocessor", false));
            
            this.TestingContext.Logger = logger;
            this.TestingContext.Logger.LogInformation("About to Start Containers for Scenario Run");
            await this.TestingContext.DockerHelper.StartContainersForScenarioRun(scenarioName, dockerServices, cancellationToken: CancellationToken.None).ConfigureAwait(false);
            this.TestingContext.Logger.LogInformation("Containers for Scenario Run Started");
        }

        [AfterScenario]
        public async Task StopSystem(){

            String? diagnosticDirectory = Environment.GetEnvironmentVariable("TP_SALE_DIAGNOSTICS");
            if (!String.IsNullOrWhiteSpace(diagnosticDirectory) &&
                String.Equals(this.ScenarioContext.ScenarioInfo.Title, "Sale Transactions", StringComparison.OrdinalIgnoreCase))
            {
                await SaleTransactionDiagnostics.CaptureAsync(this.TestingContext.DockerHelper, diagnosticDirectory);
            }

            String? estateDiagnostics = Environment.GetEnvironmentVariable("TP_ESTATE_DIAGNOSTICS");
            String scenarioTitle = this.ScenarioContext.ScenarioInfo.Title;
            if (!String.IsNullOrWhiteSpace(estateDiagnostics) &&
                (String.Equals(scenarioTitle, "Get Estate", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(scenarioTitle, "Update Estate", StringComparison.OrdinalIgnoreCase) ||
                 String.Equals(scenarioTitle, "Create Merchant", StringComparison.OrdinalIgnoreCase)))
            {
                await SaleTransactionDiagnostics.CaptureAsync(this.TestingContext.DockerHelper,
                    System.IO.Path.Combine(estateDiagnostics, scenarioTitle.Replace(" ", "")));
            }

            DockerServices sharedDockerServices = DockerServices.None;

            this.TestingContext.Logger.LogInformation("About to Stop Containers for Scenario Run");
            await this.TestingContext.DockerHelper.StopContainersForScenarioRun(sharedDockerServices).ConfigureAwait(false);
            this.TestingContext.Logger.LogInformation("Containers for Scenario Run Stopped");
        }
    }
}
