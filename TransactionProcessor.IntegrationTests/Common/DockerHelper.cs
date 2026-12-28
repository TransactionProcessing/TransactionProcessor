using DotNet.Testcontainers.Builders;
using KurrentDB.Client;
using Microsoft.Data.SqlClient;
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
    using System.Linq;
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
    public class DockerHelper : global::TransactionProcessing.Shared.IntegrationTesting.Docker.NewDockerHelper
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

        internal KurrentDBClientSettings GetDiagnosticKurrentSettings() => this.ConfigureKurrentDbSettings();
        internal String GetDiagnosticSubscriptionContainerName() => $"subscriptionservice{this.TestId:N}";
        
        public IAgencyBankingClient AgencyBankingClient;

        #endregion

        #region Constructors

        public DockerHelper(SqlServerTestRunFixture? sharedSql = null)
            : base(sharedSql) {
            this.TestingContext = new TestingContext();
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

        //public override Dictionary<String, String> GetAdditionalVariables(ContainerType containerType) {
        //    Dictionary<String, String> variables = base.GetAdditionalVariables(containerType);
        //    if (containerType == ContainerType.CallbackHandler) {
        //        variables["ASPNETCORE_ENVIRONMENT"] = "IntegrationTest";
        //    }

        //    variables["CONFIG_SERVICE_URL"] = $"https://{this.ConfigServiceContainerName}:{DockerPorts.ConfigServiceDockerPort}";

        //    return variables;
        //}

        //public override ContainerBuilder SetupCallbackHandlerContainer()
        //{
        //    this.SkipHealthChecks = false;
        //    this.AdditionalVariables[ContainerType.CallbackHandler] = new Dictionary<String, String>
        //    {
        //        ["ASPNETCORE_ENVIRONMENT"] = "IntegrationTest"
        //    };

        //    return base.SetupCallbackHandlerContainer();
        //}

        //public override Dictionary<String, String> GetCommonEnvironmentVariables()
        //{
        //    Dictionary<String, String> environmentVariables = base.GetCommonEnvironmentVariables();
        //    environmentVariables["AppSettings:TransactionProcessorApi"] = $"https://{this.TransactionProcessorContainerName}:{DockerPorts.TransactionProcessorDockerPort}";
        //    environmentVariables["AppSettings:MessagingServiceApi"] = $"https://{this.MessagingServiceContainerName}:{DockerPorts.MessagingServiceDockerPort}";
        //    return environmentVariables;
        //}

        //public override ContainerBuilder SetupSecurityServiceContainer()
        //{
        //    this.SkipHealthChecks = false;
        //    Dictionary<String, String> additionalVariables = new();
        //    additionalVariables.Add("ServiceOptions:OAuth:LegacyGrantTypeClients:password:1", "estateClient");

        //    this.AdditionalVariables.Add(ContainerType.SecurityService, additionalVariables);

        //    return base.SetupSecurityServiceContainer();
        //}

        //public override ContainerBuilder SetupTransactionProcessorContainer()
        //{
        //    if (!this.AdditionalVariables.TryGetValue(ContainerType.TransactionProcessor, out Dictionary<String, String> additionalVariables))
        //    {
        //        additionalVariables = new Dictionary<String, String>();
        //        this.AdditionalVariables.Add(ContainerType.TransactionProcessor, additionalVariables);
        //    }

        //    additionalVariables["AppSettings:HttpClientIgnoreCertificateErrors"] = "true";

        //    return base.SetupTransactionProcessorContainer();
        //}

        //public override ContainerBuilder SetupFileProcessorContainer()
        //{
        //    this.SkipHealthChecks = true;
        //    return base.SetupFileProcessorContainer();
        //}

        //public override async Task CreateSubscriptions(CancellationToken cancellationToken){
        //    List<(String streamName, String groupName, Int32 maxRetries)> subscriptions = new();
        //    subscriptions.AddRange(MessagingService.IntegrationTesting.Helpers.SubscriptionsHelper.GetSubscriptions());
        //    subscriptions.AddRange(TransactionProcessor.IntegrationTesting.Helpers.SubscriptionsHelper.GetSubscriptions());
        //    foreach ((String streamName, String groupName, Int32 maxRetries) subscription in subscriptions)
        //    {
        //        var x = subscription;
        //        x.maxRetries = 2;
        //        await this.CreatePersistentSubscription(x);
        //    }
        //}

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

        /// <summary>
        /// Starts the containers for scenario run.
        /// </summary>
        /// <param name="scenarioName">Name of the scenario.</param>
        public override async Task StartContainersForScenarioRun(String scenarioName, DockerServices dockerServices, CancellationToken cancellationToken){
            this.HostTraceFolder = Path.Combine(Directory.GetCurrentDirectory(), "trace");
            await base.StartContainersForScenarioRun(scenarioName, dockerServices, cancellationToken);

            // The shared helper's default subscription list does not include merchant schedules.
            var endpoints = await this.SubscriptionServiceClient.GetEndpointsAsync(cancellationToken);
            if (!endpoints.IsSuccessStatusCode)
            {
                throw new InvalidOperationException($"Unable to get subscription endpoints: {endpoints.StatusCode}");
            }

            EndpointDefinition transactionProcessorEndpoint = endpoints.Value.Single(
                endpoint => endpoint.Name == "Transaction Processor");
            Result scheduleSubscription = await this.CreateSubscription(
                transactionProcessorEndpoint, "$idx-ce-MerchantScheduleAggregate", "Main", cancellationToken);
            if (!scheduleSubscription.IsSuccess())
            {
                throw new InvalidOperationException($"Unable to create merchant schedule subscription: {scheduleSubscription.GetErrorMessage()}");
            }

            // The shared helper cannot probe this container over HTTPS. Wait for its HTTPS endpoint directly
            // so scenarios do not send requests while Kestrel is still starting.
            //using (HttpClient healthCheckClient = new HttpClient(new HttpClientHandler
            //{
            //    ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            //}))
            //{
            //    await Retry.For(async () =>
            //    {
            //        using HttpResponseMessage response = await healthCheckClient.GetAsync(
            //            $"https://127.0.0.1:{this.TransactionProcessorPort}/health",
            //            cancellationToken);
            //        response.EnsureSuccessStatusCode();
            //    }, TimeSpan.FromMinutes(3));
            //}

            // Setup the base address resolvers
            String SecurityServiceBaseAddressResolver(String api) => $"https://127.0.0.1:{this.HostPorts[ContainerType.SecurityService]}";
            String TransactionProcessorBaseAddressResolver(String api) => $"https://127.0.0.1:{this.HostPorts[ContainerType.TransactionProcessor]}";
            String TestHostServiceBaseAddressResolver(String api) => $"https://127.0.0.1:{this.HostPorts[ContainerType.TestHost]}";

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
            this.TestHostHttpClient.BaseAddress = new Uri($"https://127.0.0.1:{this.HostPorts[ContainerType.TestHost]}");
            this.AgencyBankingClient = new AgencyBankingClient(TestHostServiceBaseAddressResolver, httpClient, Serialise_CamelCase, this.Deserialise_CamelCase);

            this.Trace("About to configure Test Bank");
            String callbackUrl = $"https://{this.ContainerNames[ContainerType.CallbackHandler]}:{DockerPorts.CallbackHandlerPort}/api/callbacks";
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
        //public override async Task StopContainersForScenarioRun(DockerServices dockerServices)
        //{
        //    await this.RemoveEstateReadModel().ConfigureAwait(false);

        //    await base.StopContainersForScenarioRun(dockerServices);
        //}

        //private async Task RemoveEstateReadModel()
        //{
        //    //List<Guid> estateIdList = this.TestingContext.GetAllEstateIds();

        //    //foreach (Guid estateId in estateIdList)
        //    //{
        //    //    String databaseName = $"EstateReportingReadModel{estateId}";

        //    //    await Retry.For(async () =>
        //    //                    {
        //    //                        // Build the connection string (to master)
        //    //                        String connectionString = Setup.GetLocalConnectionString(databaseName);
        //    //                        EstateManagementContext context = new EstateManagementContext(connectionString);
        //    //                        await context.Database.EnsureDeletedAsync(CancellationToken.None);
        //    //                    });
        //    //}
        //}

        //protected override List<String> GetRequiredProjections()
        //{
        //    List<String> requiredProjections = new List<String>();

        //    requiredProjections.Add("CallbackHandlerEnricher.js");
        //    requiredProjections.Add("EstateAggregator.js");
        //    requiredProjections.Add("MerchantAggregator.js");
        //    requiredProjections.Add("MerchantBalanceCalculator.js");
        //    requiredProjections.Add("MerchantBalanceProjection.js");

        //    return requiredProjections;
        //}

        public override async Task StopContainersForScenarioRun(DockerServices dockerServices)
        {
            await base.StopContainersForScenarioRun(dockerServices).ConfigureAwait(false);

            // Shared SQL can contain catalogs from multiple services for this scenario.
            if (!this.UseSharedSql || this.SharedSql is null || this.TestId == Guid.Empty ||
                this.Containers.Count != 0 || this.TestNetworks.Count != 0)
                return;

            SqlServerTestRunFixture sql = this.SharedSql;
            SqlConnectionStringBuilder connectionString = new()
            {
                DataSource = $"127.0.0.1,{sql.MappedPort}",
                InitialCatalog = "master",
                UserID = sql.UserName,
                Password = sql.Password,
                Encrypt = false,
                Pooling = false,
                ConnectTimeout = 10
            };
            String testIdMarker = $"-{this.TestId:D}";
            List<String> databases = new();
            await using SqlConnection connection = new(connectionString.ConnectionString);
            await connection.OpenAsync(CancellationToken.None).ConfigureAwait(false);
            await using (SqlCommand find = new("SELECT name FROM sys.databases WHERE CHARINDEX(@testIdMarker, name) > 0", connection))
            {
                find.Parameters.AddWithValue("@testIdMarker", testIdMarker);
                await using SqlDataReader reader = await find.ExecuteReaderAsync().ConfigureAwait(false);
                while (await reader.ReadAsync().ConfigureAwait(false))
                {
                    String name = reader.GetString(0);
                    if (IsScenarioDatabase(name, this.TestId))
                        databases.Add(name);
                }
            }

            List<Exception> errors = new();
            foreach (String name in databases)
            {
                try
                {
                    // Only catalogs with this scenario's ID and an optional resource GUID are eligible.
                    await using SqlCommand drop = new(@"
DECLARE @sql nvarchar(max) = N'ALTER DATABASE ' + QUOTENAME(@name) +
    N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE ' + QUOTENAME(@name);
EXEC sys.sp_executesql @sql;", connection);
                    drop.Parameters.AddWithValue("@name", name);
                    drop.CommandTimeout = 120;
                    await drop.ExecuteNonQueryAsync().ConfigureAwait(false);
                    this.Trace($"Dropped scenario database [{name}]");
                }
                catch (Exception exception)
                {
                    errors.Add(new InvalidOperationException($"Failed to drop scenario database [{name}].", exception));
                }
            }

            if (errors.Count > 0)
                throw new AggregateException("Failed to clean up databases for the scenario.", errors);
        }

        internal static Boolean IsScenarioDatabase(String name, Guid testId)
        {
            if (testId == Guid.Empty || String.IsNullOrEmpty(name))
                return false;

            String marker = $"-{testId:D}";
            Int32 markerIndex = name.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (markerIndex <= 0)
                return false;

            String suffix = name.Substring(markerIndex + marker.Length);
            return suffix.Length == 0 ||
                   (suffix.StartsWith("-", StringComparison.Ordinal) && Guid.TryParseExact(suffix.Substring(1), "D", out _));
        }

        protected override async Task<Result> CreateSubscription(EndpointDefinition endpointDefinition, String indexName, String tag, CancellationToken cancellationToken) {
            if (endpointDefinition == null) {
                return Results.Fail("Endpoint definition must not be null");
            }

            if (this.SubscriptionServiceClient == null) {
                return Results.Fail("SubscriptionServiceClient needs initialised");
            }

            // Check if the endpoint exists already
            SubscriptionApiResponse<IReadOnlyCollection<EndpointDefinition>> existingEndpoints = await this.SubscriptionServiceClient.GetEndpointsAsync(cancellationToken);
            if (existingEndpoints.IsSuccessStatusCode == false) {
                return Results.Fail($"Error getting existing endpoints Status Code = {existingEndpoints.StatusCode}");
            }


            if (existingEndpoints.Value.SingleOrDefault(s => s.Url == endpointDefinition.Url) == null) {
                // Need to create a new endpoint here
                SubscriptionApiResponse<EndpointDefinition> result = await this.SubscriptionServiceClient.CreateEndpointAsync(endpointDefinition, cancellationToken);
                if (result.IsSuccessStatusCode == false)
                    return Results.Fail($"Error creating endpoint name {endpointDefinition.Name} Status Code = {result.StatusCode}");
            }

            String subscriptionId = $"{indexName}_{endpointDefinition.Name}_{tag}";

            SubscriptionApiResponse<IReadOnlyCollection<SubscriptionDefinition>> subscriptionConfigList = await this.SubscriptionServiceClient.GetSubscriptionConfigurationsAsync(cancellationToken);

            if (!subscriptionConfigList.IsSuccessStatusCode)
                return Results.Fail($"Error getting subscription configurations Status Code = {subscriptionConfigList.StatusCode}");

            if (subscriptionConfigList.Value.SingleOrDefault(x => x.SubscriptionId == subscriptionId) == null) {
                SubscriptionConfigurationRequest subscriptionConfigurationRequest = new();
                subscriptionConfigurationRequest = subscriptionConfigurationRequest with {
                    ContinueOnParked = true,
                    CheckpointBatchSize = 100,
                    EndpointUrl = endpointDefinition.Url,
                    RetryDelaySeconds = 5,
                    RetryMaxAttempts = 2,
                    SecondaryIndexName = indexName,
                    SoftDeleteParked = true,
                    SubscriptionId = subscriptionId,
                    Tag = tag,
                    TimeoutSeconds = 60,
                };

                SubscriptionApiResponse<SubscriptionDefinition> result = await this.SubscriptionServiceClient.CreateSubscriptionConfigurationAsync(subscriptionConfigurationRequest, cancellationToken);
                if (result.IsSuccessStatusCode == false)
                    return Results.Fail($"Error subscription configuration id {subscriptionConfigurationRequest.SubscriptionId} Status Code = {result.StatusCode}");
            }

            return Results.Ok();
        }

        #endregion
    }
}

