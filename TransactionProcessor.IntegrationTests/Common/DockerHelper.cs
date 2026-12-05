using DotNet.Testcontainers.Builders;
using KurrentDB.Client;
using System.IO;
using TestHosts.Clients;
using TransactionProcessing.UnionResults;
using TransactionProcessor.Database.Contexts;

namespace TransactionProcessor.IntegrationTests.Common
{
    using Client;
    using EventStore.Client;
    using global::TransactionProcessing.Shared.IntegrationTesting;
    using global::TransactionProcessing.Shared.IntegrationTesting.TestContainers;
    using global::TransactionProcessing.Shared.Serialisation;
    using SecurityService.Client;
    using Shouldly;
    using System;
    using System.Collections.Generic;
    using System.Net.Http;
    using System.Text;
    using System.Text.Json;
    using System.Threading;
    using System.Threading.Tasks;
    using Retry = IntegrationTests.Retry;

    /// <summary>
    /// 
    /// </summary>
    /// <seealso cref="TransactionProcessing.Shared.IntegrationTesting.DockerHelper" />
    public class DockerHelper : global::TransactionProcessing.Shared.IntegrationTesting.TestContainers.DockerHelper
    {
        #region Fields
        public static String TestBankAccountNumber = "12345678";

        /// <summary>
        /// The test bank sort code
        /// </summary>
        public static String TestBankSortCode = "112233";

        public HttpClient TestHostHttpClient;
        
        /// <summary>
        /// The security service client
        /// </summary>
        public ISecurityServiceClient SecurityServiceClient;
        
        /// <summary>
        /// The transaction processor client
        /// </summary>
        public ITransactionProcessorClient TransactionProcessorClient;

        private readonly TestingContext TestingContext;

        public KurrentDBProjectionManagementClient ProjectionManagementClient;
        
        public IAgencyBankingClient AgencyBankingClient;

        #endregion

        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="DockerHelper" /> class.
        /// </summary>
        /// <param name="logger">The logger.</param>
        /// <param name="testingContext">The testing context.</param>
        public DockerHelper() {
            this.TestingContext = new TestingContext();
            StringSerialiser.Initialise((IStringSerialiser)new SystemTextJsonSerializer(SystemTextJsonSerializer.GetDefaultJsonSerializerOptions()));
        }

        #endregion

        #region Methods

        private async Task ConfigureTestBank(String sortCode,
                                             String accountNumber,
                                             String callbackUrl)
        {
            this.Trace(this.TestHostHttpClient.BaseAddress.ToString());

            var hostConfig = new
            {
                sort_code = sortCode,
                account_number = accountNumber,
                callback_url = callbackUrl
            };

            await Retry.For(async () =>
            {
                HttpRequestMessage requestMessage = new HttpRequestMessage(HttpMethod.Post, "/api/testbank/configuration");
                requestMessage.Content = new StringContent(StringSerialiser.Serialise(hostConfig), Encoding.UTF8, "application/json");
                var responseMessage = await this.TestHostHttpClient.SendAsync(requestMessage);
                responseMessage.IsSuccessStatusCode.ShouldBeTrue();
            });
        }
        public override ContainerBuilder SetupCallbackHandlerContainer()
        {
            this.SkipHealthChecks = false;
            this.AdditionalVariables[ContainerType.CallbackHandler] = new Dictionary<String, String>
            {
                ["ASPNETCORE_ENVIRONMENT"] = "IntegrationTest"
            };

            return base.SetupCallbackHandlerContainer();
        }

        //public override ContainerBuilder SetupTransactionProcessorContainer()
        //{
        //    if (this.IntegrationTestCertificate is null)
        //    {
        //        throw new InvalidOperationException("Integration test certificate was not initialised before TransactionProcessor container setup.");
        //    }

        //    this.AdditionalVariables.Add(ContainerType.TransactionProcessor, new Dictionary<String, String>
        //    {
        //        ["OperatorConfiguration:AgencyBanking:Url"] = $"http://{this.TestHostContainerName}:{DockerPorts.TestHostPort}/api/agencybanking",
        //        ["ServiceOptions:KestrelOptions:Path"] = this.IntegrationTestCertificate.GetContainerCertificatePath(),
        //        ["ServiceOptions:KestrelOptions:Password"] = this.IntegrationTestCertificate.Password,
        //        ["HealthMonitoring:Service:HealthUrl"] = "https://localhost:5002/healthui"
        //    });

        //    this.SkipHealthChecks = true;
        //    Dictionary<String, String> environmentVariables = this.GetCommonEnvironmentVariables();
        //    environmentVariables.Add("urls", $"https://*:{DockerPorts.TransactionProcessorDockerPort}");
        //    environmentVariables.Add("AppSettings:SubscriptionFilter", "TransactionProcessor");
        //    environmentVariables.Add("OperatorConfiguration:Safaricom:Url", $"http://{this.TestHostContainerName}:{DockerPorts.TestHostPort}/api/safaricom");
        //    environmentVariables.Add("OperatorConfiguration:PataPawaPostPay:Url", $"http://{this.TestHostContainerName}:{DockerPorts.TestHostPort}/PataPawaPostPayService/basichttp");
        //    environmentVariables.Add("OperatorConfiguration:PataPawaPrePay:Url", $"http://{this.TestHostContainerName}:{DockerPorts.TestHostPort}/api/patapawaprepay");
        //    environmentVariables.Add("ConnectionStrings:TransactionProcessorReadModel", this.SetConnectionString("TransactionProcessorReadModel", this.UseSecureSqlServerDatabase));

        //    foreach (KeyValuePair<String, String> additionalVariable in this.GetAdditionalVariables(ContainerType.TransactionProcessor))
        //    {
        //        environmentVariables.Add(additionalVariable.Key, additionalVariable.Value);
        //    }

        //    (String imageName, Boolean useLatest) imageDetails = this.GetImageDetails(ContainerType.TransactionProcessor).Data;
        //    return new ContainerBuilder(imageDetails.imageName)
        //        .WithName(this.TransactionProcessorContainerName)
        //        .WithEnvironment(environmentVariables)
        //        .MountHostFolder(this.HostTraceFolder)
        //        .WithPortBinding(DockerPorts.TransactionProcessorDockerPort, true)
        //        .WithResourceMapping(this.IntegrationTestCertificate.CertificateDirectory,
        //                             this.IntegrationTestCertificate.ContainerCertificateDirectory);
        //}

        //public override ContainerBuilder SetupMessagingServiceContainer()
        //{
        //    if (this.IntegrationTestCertificate is null)
        //    {
        //        throw new InvalidOperationException("Integration test certificate was not initialised before MessagingService container setup.");
        //    }

        //    this.SkipHealthChecks = true;
        //    this.AdditionalVariables[ContainerType.MessagingService] = new Dictionary<String, String>
        //    {
        //        ["MessagingService:Https:CertificatePath"] = this.IntegrationTestCertificate.GetContainerCertificatePath(),
        //        ["MessagingService:Https:CertificatePassword"] = this.IntegrationTestCertificate.Password
        //    };

        //    return base.SetupMessagingServiceContainer()
        //        .WithResourceMapping(this.IntegrationTestCertificate.CertificateDirectory,
        //                             this.IntegrationTestCertificate.ContainerCertificateDirectory);
        //}

        public override Dictionary<String, String> GetCommonEnvironmentVariables()
        {
            Dictionary<String, String> environmentVariables = base.GetCommonEnvironmentVariables();
            environmentVariables["AppSettings:TransactionProcessorApi"] = $"https://{this.TransactionProcessorContainerName}:{DockerPorts.TransactionProcessorDockerPort}";
            environmentVariables["AppSettings:MessagingServiceApi"] = $"https://{this.MessagingServiceContainerName}:{DockerPorts.MessagingServiceDockerPort}";
            return environmentVariables;
        }

        public override ContainerBuilder SetupSecurityServiceContainer()
        {
            this.SkipHealthChecks = false;
            Dictionary<String, String> additionalVariables = new();
            additionalVariables.Add("ServiceOptions:OAuth:LegacyGrantTypeClients:password:1", "estateClient");

            this.AdditionalVariables.Add(ContainerType.SecurityService, additionalVariables);

            return base.SetupSecurityServiceContainer();
        }

        public override ContainerBuilder SetupTransactionProcessorContainer()
        {
            if (!this.AdditionalVariables.TryGetValue(ContainerType.TransactionProcessor, out Dictionary<String, String> additionalVariables))
            {
                additionalVariables = new Dictionary<String, String>();
                this.AdditionalVariables.Add(ContainerType.TransactionProcessor, additionalVariables);
            }

            additionalVariables["AppSettings:HttpClientIgnoreCertificateErrors"] = "true";

            return base.SetupTransactionProcessorContainer();
        }

        public override ContainerBuilder SetupFileProcessorContainer()
        {
            this.SkipHealthChecks = true;
            return base.SetupFileProcessorContainer();
        }

        //public override ContainerBuilder SetupTestHostContainer()
        //{
        //    this.Trace("About to Start Test Hosts Container");

        //    Dictionary<String, String> environmentVariables = this.GetCommonEnvironmentVariables();
        //    environmentVariables.Add("ConnectionStrings:TestBankReadModel", this.SetConnectionString("TestBankReadModel", this.UseSecureSqlServerDatabase));
        //    environmentVariables.Add("ConnectionStrings:PataPawaReadModel", this.SetConnectionString("PataPawaReadModel", this.UseSecureSqlServerDatabase));
        //    environmentVariables.Add("ConnectionStrings:AgencyBankingReadModel", this.SetConnectionString("AgencyBankingReadModel", this.UseSecureSqlServerDatabase));
        //    //environmentVariables.Add("ASPNETCORE_ENVIRONMENT", "IntegrationTest");

        //    Dictionary<String, String> additionalEnvironmentVariables = this.GetAdditionalVariables(ContainerType.TestHost);

        //    foreach (KeyValuePair<String, String> additionalEnvironmentVariable in additionalEnvironmentVariables)
        //    {
        //        environmentVariables.Add(additionalEnvironmentVariable.Key, additionalEnvironmentVariable.Value);
        //    }

        //    (String imageName, Boolean useLatest) imageDetails = this.GetImageDetails(ContainerType.TestHost).Data;

        //    ContainerBuilder testHostContainer = new ContainerBuilder(imageDetails.imageName)
        //        .WithName(this.TestHostContainerName)  // similar to WithName()
        //        .WithEnvironment(environmentVariables)
        //        .MountHostFolder(this.HostTraceFolder)
        //        .WithPortBinding(DockerPorts.TestHostPort, true);

        //    return testHostContainer;
        //}

        public override async Task CreateSubscriptions(CancellationToken cancellationToken){
            List<(String streamName, String groupName, Int32 maxRetries)> subscriptions = new();
            subscriptions.AddRange(MessagingService.IntegrationTesting.Helpers.SubscriptionsHelper.GetSubscriptions());
            subscriptions.AddRange(TransactionProcessor.IntegrationTesting.Helpers.SubscriptionsHelper.GetSubscriptions());
            foreach ((String streamName, String groupName, Int32 maxRetries) subscription in subscriptions)
            {
                var x = subscription;
                x.maxRetries = 2;
                await this.CreatePersistentSubscription(x);
            }
        }

        String Serialise(Object arg)
        {
            return StringSerialiser.Serialise<Object>(arg, new SerialiserOptions(SerialiserPropertyFormat.SnakeCase));
        }

        Object Deserialise(String arg, Type type)
        {
            return StringSerialiser.DeserializeObject<Object>(arg, type, new SerialiserOptions(SerialiserPropertyFormat.SnakeCase));
        }

        String Serialise_CamelCase(Object arg)
        {
            return StringSerialiser.Serialise<Object>(arg, new SerialiserOptions(SerialiserPropertyFormat.CamelCase));
        }

        Object Deserialise_CamelCase(String arg, Type type)
        {
            return StringSerialiser.DeserializeObject<Object>(arg, type, new SerialiserOptions(SerialiserPropertyFormat.CamelCase));
        }

        public String AccessToken;

        protected override IReadOnlyList<IReadOnlyList<DockerServices>> GetStartupGroups()
        {
            return new IReadOnlyList<DockerServices>[]
            {
                new[] { DockerServices.SqlServer },
                new[] { DockerServices.KurrentDb },
                new[] { DockerServices.SubscriptionService },
                new[] { DockerServices.MessagingService },
                new[] { DockerServices.SecurityService },
                new[] { DockerServices.CallbackHandler },
                new[] { DockerServices.TestHost },
                new[] { DockerServices.TransactionProcessor },
                new[] { DockerServices.FileProcessor },
                new[] { DockerServices.TransactionProcessorAcl },
                new[] { DockerServices.ConfigurationHost },
                new[] { DockerServices.EstateReporting },
                new[] { DockerServices.EstateManagementUI }
            };
        }

        /// <summary>
        /// Starts the containers for scenario run.
        /// </summary>
        /// <param name="scenarioName">Name of the scenario.</param>
        public override async Task StartContainersForScenarioRun(String scenarioName, DockerServices dockerServices, CancellationToken cancellationToken){
            this.HostTraceFolder = Path.Combine(Directory.GetCurrentDirectory(), "trace");
            await base.StartContainersForScenarioRun(scenarioName, dockerServices, cancellationToken);

            // The shared helper cannot probe this container over HTTPS. Wait for its HTTPS endpoint directly
            // so scenarios do not send requests while Kestrel is still starting.
            using (HttpClient healthCheckClient = new HttpClient(new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            }))
            {
                await Retry.For(async () =>
                {
                    using HttpResponseMessage response = await healthCheckClient.GetAsync(
                        $"https://127.0.0.1:{this.TransactionProcessorPort}/health",
                        cancellationToken);
                    response.EnsureSuccessStatusCode();
                }, TimeSpan.FromMinutes(3));
            }

            // Setup the base address resolvers
            String SecurityServiceBaseAddressResolver(String api) => $"https://127.0.0.1:{this.SecurityServicePort}";
            String TransactionProcessorBaseAddressResolver(String api) => $"https://127.0.0.1:{this.TransactionProcessorPort}";
            String TestHostServiceBaseAddressResolver(String api) => $"https://127.0.0.1:{this.TestHostServicePort}";

            HttpClientHandler clientHandler = new HttpClientHandler
                                              {
                                                  ServerCertificateCustomValidationCallback = (message,
                                                                                               certificate2,
                                                                                               arg3,
                                                                                               arg4) =>
                                                                                              {
                                                                                                  return true;
                                                                                              }
                                              };
            HttpClient httpClient = new(clientHandler);
            this.SecurityServiceClient = new SecurityServiceClient(SecurityServiceBaseAddressResolver, httpClient, Serialise, Deserialise);
            this.TransactionProcessorClient = new TransactionProcessorClient(TransactionProcessorBaseAddressResolver, httpClient, Serialise, Deserialise);
            this.TestHostHttpClient= new HttpClient(clientHandler);
            this.TestHostHttpClient.BaseAddress = new Uri($"https://127.0.0.1:{this.TestHostServicePort}");
            this.AgencyBankingClient = new AgencyBankingClient(TestHostServiceBaseAddressResolver, httpClient, Serialise_CamelCase, this.Deserialise_CamelCase);

            this.Trace("About to configure Test Bank");
            String callbackUrl = $"https://{this.CallbackHandlerContainerName}:{DockerPorts.CallbackHandlerDockerPort}/api/callbacks";
            await this.ConfigureTestBank(DockerHelper.TestBankSortCode, DockerHelper.TestBankAccountNumber, callbackUrl);
            this.Trace("Test Bank Configured");

            this.ProjectionManagementClient = new KurrentDBProjectionManagementClient(this.ConfigureKurrentDbSettings());

            var bootstrapToken = await this.SecurityServiceClient.GetToken("management-bootstrap", "management-bootstrap-secret", CancellationToken.None);
            if (bootstrapToken.IsSuccess() == false || String.IsNullOrWhiteSpace(bootstrapToken.Data?.AccessToken))
            {
                throw new InvalidOperationException("Unable to obtain the integration-test management bootstrap token.");
            }
            this.AccessToken = bootstrapToken.Data.AccessToken;
        }

        /// <summary>
        /// Stops the containers for scenario run.
        /// </summary>
        public override async Task StopContainersForScenarioRun(DockerServices dockerServices)
        {
            await this.RemoveEstateReadModel().ConfigureAwait(false);

            await base.StopContainersForScenarioRun(dockerServices);
        }
        
        private async Task RemoveEstateReadModel()
        {
            //List<Guid> estateIdList = this.TestingContext.GetAllEstateIds();

            //foreach (Guid estateId in estateIdList)
            //{
            //    String databaseName = $"EstateReportingReadModel{estateId}";

            //    await Retry.For(async () =>
            //                    {
            //                        // Build the connection string (to master)
            //                        String connectionString = Setup.GetLocalConnectionString(databaseName);
            //                        EstateManagementContext context = new EstateManagementContext(connectionString);
            //                        await context.Database.EnsureDeletedAsync(CancellationToken.None);
            //                    });
            //}
        }

        protected override List<String> GetRequiredProjections()
        {
            List<String> requiredProjections = new List<String>();

            requiredProjections.Add("CallbackHandlerEnricher.js");
            requiredProjections.Add("EstateAggregator.js");
            requiredProjections.Add("MerchantAggregator.js");
            requiredProjections.Add("MerchantBalanceCalculator.js");
            requiredProjections.Add("MerchantBalanceProjection.js");

            return requiredProjections;
        }
        
        #endregion
    }
}

