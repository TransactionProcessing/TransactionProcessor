using Lamar;
using Lamar.Microsoft.DependencyInjection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using NLog;
using NLog.Extensions.Logging;
using Sentry.Extensibility;
using TransactionProcessing.Shared.General;
using Logger = TransactionProcessing.Shared.Logger.Logger;
using NlogLogger = TransactionProcessing.Shared.Logger.NlogLogger;
using TransactionProcessing.Shared.Middleware;
using TransactionProcessing.Shared.Serialisation;
using System.Diagnostics.CodeAnalysis;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using TransactionProcessor.Bootstrapper;
using TransactionProcessor.Endpoints;
using HealthChecks.UI.Client;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Prometheus;
using TransactionProcessing.Shared.EventStore.Aggregate;
using TransactionProcessing.Shared.Extensions;
using TransactionProcessing.ApiDefaults;
using TransactionProcessing.CertificateDefaults;
using TransactionProcessing.ConfigurationService;

namespace TransactionProcessor;

[ExcludeFromCodeCoverage]
public partial class Program
{
    protected Program()
    {
    }

    public static void Main(string[] args)
    {
        BuildApplication(args).Run();
    }

    public static WebApplication BuildApplication(string[] args)
    {
        string contentRoot = Directory.GetCurrentDirectory();
        string nlogConfigPath = Path.Combine(contentRoot, "nlog.config");

        LogManager.Setup(b =>
        {
            b.SetupLogFactory(setup =>
            {
                setup.AddCallSiteHiddenAssembly(typeof(NlogLogger).Assembly);
                setup.AddCallSiteHiddenAssembly(typeof(TransactionProcessing.Shared.Logger.Logger).Assembly);
                setup.AddCallSiteHiddenAssembly(typeof(TenantMiddleware).Assembly);
            });
            b.LoadConfigurationFromFile(nlogConfigPath);
        });

        WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
        builder.WebHost.ConfigureTransactionProcessingHttps();
        builder.WebHost.ConfigureKestrel(options => {
            options.ListenAnyIP(5002, listenOptions => listenOptions.UseHttps());
        });
        builder.Host.UseWindowsService();
        builder.Host.UseLamar();

        ConfigureLogging(builder);
        bool isIntegrationTest = builder.Environment.IsEnvironment("IntegrationTest");
        // Now get the values from the config
        IReadOnlySet<IConfigurationProvider> trackedProviders = builder.Configuration.TrackConfigurationProviders(configuration => {
            if (isIntegrationTest == false) {
                configuration.AddConfigurationService(options => {
                    string? configServiceUrl = Environment.GetEnvironmentVariable("CONFIG_SERVICE_URL");
                    string baseAddress = string.IsNullOrWhiteSpace(configServiceUrl)
                        ? configuration["ConfigurationHost:BaseAddress"]!
                        : configServiceUrl;
                    options.BaseAddress = new Uri(baseAddress);
                    options.ServiceId = configuration["ConfigurationHost:ServiceId"]!;
                    options.ApiKey = configuration["ConfigurationHost:ApiKey"]!;
                });
            }
            else {
                configuration.AddInMemoryCollection(new Dictionary<string, string?> {
                    ["SecurityConfiguration:ApiName"] = "transactionProcessor",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:0"] = "EstateCreatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:1"] = "SecurityUserAddedToEstateEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:2"] = "EstateReferenceAllocatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:3"] = "OperatorAddedToEstateEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:4"] = "OperatorRemovedFromEstateEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:5"] = "MerchantCreatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:6"] = "MerchantReferenceAllocatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:7"] = "AddressAddedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:8"] = "ContactAddedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:9"] = "SecurityUserAddedToMerchantEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:10"] = "DeviceAddedToMerchantEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:11"] = "DeviceSwappedForMerchantEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:12"] = "OperatorAssignedToMerchantEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:13"] = "OperatorRemovedFromMerchantEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:14"] = "SettlementScheduleChangedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:15"] = "ContractAddedToMerchantEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:16"] = "ContractRemovedFromMerchantEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:17"] = "MerchantNameUpdatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:18"] = "MerchantAddressLine1UpdatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:19"] = "MerchantAddressLine2UpdatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:20"] = "MerchantAddressLine3UpdatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:21"] = "MerchantAddressLine4UpdatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:22"] = "MerchantCountyUpdatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:23"] = "MerchantRegionUpdatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:24"] = "MerchantTownUpdatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:25"] = "MerchantPostalCodeUpdatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:26"] = "MerchantContactNameUpdatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:27"] = "MerchantContactEmailAddressUpdatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:28"] = "MerchantContactPhoneNumberUpdatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:29"] = "ContractCreatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:30"] = "FixedValueProductAddedToContractEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:31"] = "VariableValueProductAddedToContractEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:32"] = "TransactionFeeForProductAddedToContractEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:33"] = "TransactionFeeForProductDisabledEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:34"] = "TransactionHasBeenCompletedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:35"] = "TransactionTimingsAddedToTransactionEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:36"] = "SettledMerchantFeeAddedToTransactionEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:37"] = "MerchantFeeSettledEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:38"] = "TransactionCostInformationRecordedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:39"] = "FloatCreditPurchasedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:40"] = "FloatCreatedForContractProductEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:41"] = "FloatDecreasedByTransactionEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:42"] = "TransactionHasStartedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:43"] = "AdditionalRequestDataRecordedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:44"] = "AdditionalResponseDataRecordedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:45"] = "TransactionHasBeenLocallyAuthorisedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:46"] = "TransactionHasBeenLocallyDeclinedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:47"] = "TransactionAuthorisedByOperatorEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:48"] = "TransactionDeclinedByOperatorEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:49"] = "ProductDetailsAddedToTransactionEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:50"] = "TransactionSourceAddedToTransactionEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:51"] = "ReconciliationHasStartedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:52"] = "OverallTotalsRecordedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:53"] = "ReconciliationHasBeenLocallyAuthorisedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:54"] = "ReconciliationHasBeenLocallyDeclinedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:55"] = "ReconciliationHasCompletedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:56"] = "OperatorCreatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:57"] = "OperatorNameUpdatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:58"] = "OperatorRequireCustomMerchantNumberChangedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:59"] = "OperatorRequireCustomTerminalNumberChangedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:60"] = "StatementCreatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:61"] = "TransactionAddedToStatementEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:62"] = "SettledFeeAddedToStatementEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:63"] = "StatementGeneratedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:64"] = "SettlementCreatedForDateEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:65"] = "MerchantFeeAddedPendingSettlementEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:66"] = "SettlementCompletedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:67"] = "SettlementProcessingStartedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:68"] = "ImportLogCreatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:69"] = "FileAddedToImportLogEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:70"] = "FileCreatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:71"] = "FileLineAddedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:72"] = "FileLineProcessingSuccessfulEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:73"] = "FileLineProcessingFailedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:74"] = "FileLineProcessingIgnoredEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:75"] = "FileProcessingCompletedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:76"] = "MerchantOpeningHoursUpdatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:77"] = "MerchantScheduleCreatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:78"] = "MerchantScheduleMonthUpdatedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:79"] = "FileLineTransactionDispatchFailedEvent",
                    ["AppSettings:EventHandlerConfiguration:TransactionProcessor.BusinessLogic.EventHandling.ReadModelDomainEventHandler, TransactionProcessor.BusinessLogic:80"] = "DuplicateFileLineAddedEvent",
                    ["AppSettings:EventHandlerConfigurationDomain:TransactionProcessor.BusinessLogic.EventHandling.TransactionDomainEventHandler,TransactionProcessor.BusinessLogic:0"] = "CustomerEmailReceiptRequestedEvent",
                    ["AppSettings:EventHandlerConfigurationDomain:TransactionProcessor.BusinessLogic.EventHandling.TransactionDomainEventHandler,TransactionProcessor.BusinessLogic:1"] = "TransactionHasBeenCompletedEvent",
                    ["AppSettings:EventHandlerConfigurationDomain:TransactionProcessor.BusinessLogic.EventHandling.TransactionDomainEventHandler,TransactionProcessor.BusinessLogic:2"] = "SettledMerchantFeeAddedToTransactionEvent",
                    ["AppSettings:EventHandlerConfigurationDomain:TransactionProcessor.BusinessLogic.EventHandling.TransactionDomainEventHandler,TransactionProcessor.BusinessLogic:3"] = "MerchantFeeSettledEvent",
                    ["AppSettings:EventHandlerConfigurationDomain:TransactionProcessor.BusinessLogic.EventHandling.TransactionDomainEventHandler,TransactionProcessor.BusinessLogic:4"] = "TransactionCostInformationRecordedEvent",
                    ["AppSettings:EventHandlerConfigurationDomain:TransactionProcessor.BusinessLogic.EventHandling.TransactionDomainEventHandler,TransactionProcessor.BusinessLogic:5"] = "FloatCreditPurchasedEvent",
                    ["AppSettings:EventHandlerConfigurationDomain:TransactionProcessor.BusinessLogic.EventHandling.TransactionDomainEventHandler,TransactionProcessor.BusinessLogic:6"] = "MerchantFeePendingSettlementAddedToTransactionEvent",
                    ["AppSettings:EventHandlerConfigurationDomain:TransactionProcessor.BusinessLogic.EventHandling.MerchantDomainEventHandler,TransactionProcessor.BusinessLogic:0"] = "CallbackReceivedEnrichedEvent",
                    ["AppSettings:EventHandlerConfigurationDomain:TransactionProcessor.BusinessLogic.EventHandling.MerchantDomainEventHandler,TransactionProcessor.BusinessLogic:1"] = "StatementGeneratedEvent",
                    ["AppSettings:EventHandlerConfigurationDomain:TransactionProcessor.BusinessLogic.EventHandling.MerchantStatementDomainEventHandler,TransactionProcessor.BusinessLogic:0"] = "TransactionHasBeenCompletedEvent",
                    ["AppSettings:EventHandlerConfigurationDomain:TransactionProcessor.BusinessLogic.EventHandling.MerchantStatementDomainEventHandler,TransactionProcessor.BusinessLogic:1"] = "StatementCreatedForDateEvent",
                    ["AppSettings:EventHandlerConfigurationDomain:TransactionProcessor.BusinessLogic.EventHandling.MerchantStatementDomainEventHandler,TransactionProcessor.BusinessLogic:2"] = "StatementGeneratedEvent",
                    ["AppSettings:EventHandlerConfigurationDomain:TransactionProcessor.BusinessLogic.EventHandling.MerchantStatementDomainEventHandler,TransactionProcessor.BusinessLogic:3"] = "MerchantFeeSettledEvent",
                    ["AppSettings:EventHandlerConfigurationDomain:TransactionProcessor.BusinessLogic.EventHandling.MerchantStatementDomainEventHandler,TransactionProcessor.BusinessLogic:4"] = "StatementBuiltEvent",
                    ["AppSettings:EventHandlerConfigurationDomain:TransactionProcessor.BusinessLogic.EventHandling.MerchantStatementDomainEventHandler,TransactionProcessor.BusinessLogic:5"] = "ManualDepositMadeEvent",
                    ["AppSettings:EventHandlerConfigurationOrdered:TransactionProcessor.ProjectionEngine.EventHandling.EventHandler,TransactionProcessor.ProjectionEngine:0"] = "EstateCreatedEvent",
                    ["AppSettings:EventHandlerConfigurationOrdered:TransactionProcessor.ProjectionEngine.EventHandling.EventHandler,TransactionProcessor.ProjectionEngine:1"] = "MerchantCreatedEvent",
                    ["AppSettings:EventHandlerConfigurationOrdered:TransactionProcessor.ProjectionEngine.EventHandling.EventHandler,TransactionProcessor.ProjectionEngine:2"] = "ManualDepositMadeEvent",
                    ["AppSettings:EventHandlerConfigurationOrdered:TransactionProcessor.ProjectionEngine.EventHandling.EventHandler,TransactionProcessor.ProjectionEngine:3"] = "WithdrawalMadeEvent",
                    ["AppSettings:EventHandlerConfigurationOrdered:TransactionProcessor.ProjectionEngine.EventHandling.EventHandler,TransactionProcessor.ProjectionEngine:4"] = "AutomaticDepositMadeEvent",
                    ["AppSettings:EventHandlerConfigurationOrdered:TransactionProcessor.ProjectionEngine.EventHandling.EventHandler,TransactionProcessor.ProjectionEngine:5"] = "TransactionHasStartedEvent",
                    ["AppSettings:EventHandlerConfigurationOrdered:TransactionProcessor.ProjectionEngine.EventHandling.EventHandler,TransactionProcessor.ProjectionEngine:6"] = "TransactionHasBeenCompletedEvent",
                    ["AppSettings:EventHandlerConfigurationOrdered:TransactionProcessor.ProjectionEngine.EventHandling.EventHandler,TransactionProcessor.ProjectionEngine:7"] = "SettledMerchantFeeAddedToTransactionEvent",
                    ["AppSettings:EventHandlerConfigurationOrdered:TransactionProcessor.ProjectionEngine.EventHandling.EventHandler,TransactionProcessor.ProjectionEngine:8"] = "VoucherGeneratedEvent",
                    ["AppSettings:EventHandlerConfigurationOrdered:TransactionProcessor.ProjectionEngine.EventHandling.EventHandler,TransactionProcessor.ProjectionEngine:9"] = "VoucherIssuedEvent",
                    ["AppSettings:EventHandlerConfigurationOrdered:TransactionProcessor.ProjectionEngine.EventHandling.EventHandler,TransactionProcessor.ProjectionEngine:10"] = "BarcodeAddedEvent",
                    ["AppSettings:EventHandlerConfigurationOrdered:TransactionProcessor.ProjectionEngine.EventHandling.EventHandler,TransactionProcessor.ProjectionEngine:11"] = "VoucherFullyRedeeemedEvent",
                    ["AppSettings:EventStateConfig:EstateCreatedEvent"] = "MerchantBalanceProjectionState",
                    ["AppSettings:EventStateConfig:MerchantCreatedEvent"] = "MerchantBalanceProjectionState",
                    ["AppSettings:EventStateConfig:ManualDepositMadeEvent"] = "MerchantBalanceProjectionState",
                    ["AppSettings:EventStateConfig:WithdrawalMadeEvent"] = "MerchantBalanceProjectionState",
                    ["AppSettings:EventStateConfig:AutomaticDepositMadeEvent"] = "MerchantBalanceProjectionState",
                    ["AppSettings:EventStateConfig:TransactionHasStartedEvent"] = "MerchantBalanceProjectionState",
                    ["AppSettings:EventStateConfig:TransactionHasBeenCompletedEvent"] = "MerchantBalanceProjectionState",
                    ["AppSettings:EventStateConfig:SettledMerchantFeeAddedToTransactionEvent"] = "MerchantBalanceProjectionState",
                    ["AppSettings:EventStateConfig:VoucherGeneratedEvent"] = "VoucherState",
                    ["AppSettings:EventStateConfig:VoucherIssuedEvent"] = "VoucherState",
                    ["AppSettings:EventStateConfig:BarcodeAddedEvent"] = "VoucherState",
                    ["AppSettings:EventStateConfig:VoucherFullyRedeeemedEvent"] = "VoucherState",
                    ["OperatorConfiguration:Safaricom:LoginId"] = "D-S136",
                    ["OperatorConfiguration:Safaricom:MSISDN"] = "700945625",
                    ["OperatorConfiguration:Safaricom:Pin"] = "0322",
                    ["OperatorConfiguration:Safaricom:Password"] = "@SafePay33",
                    ["OperatorConfiguration:Safaricom:ExtCode"] = "SA",
                    ["OperatorConfiguration:PataPawaPostPay:Username"] = "testuser1",
                    ["OperatorConfiguration:PataPawaPostPay:Password"] = "password1",
                    ["OperatorConfiguration:PataPawaPostPay:ApiLogonRequired"] = "true",
                    ["OperatorConfiguration:PataPawaPrePay:Username"] = "operatora",
                    ["OperatorConfiguration:PataPawaPrePay:Password"] = "1234567898",
                    ["OperatorConfiguration:PataPawaPrePay:ApiLogonRequired"] = "true",
                    ["OperatorConfiguration:AgencyBanking:ApiLogonRequired"] = "false",
                    ["AppSettings:SubscriptionConfiguration:InternalSubscriptionService"] = "true",
                    ["AppSettings:SubscriptionConfiguration:PersistentSubscriptionPollingInSeconds"] = "480",
                    ["AppSettings:SubscriptionConfiguration:InternalSubscriptionServiceCacheDuration"] = "120",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:0:WorkerName"] = "Transaction Processor Main",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:0:IncludeGroups"] = "Transaction Processor",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:0:IgnoreGroups"] = "Domain, Ordered,local-",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:0:Enabled"] = "true",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:0:InflightMessages"] = "20",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:0:IsOrdered"] = "false",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:0:IsDomainOnly"] = "false",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:0:InstanceCount"] = "1",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:0:EventHandlerConfiguration"] = "EventHandlerConfiguration",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:1:WorkerName"] = "Transaction Processor Domain",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:1:IncludeGroups"] = "Transaction Processor - Domain",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:1:IgnoreGroups"] = "Ordered,local-",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:1:Enabled"] = "true",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:1:InflightMessages"] = "20",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:1:IsOrdered"] = "false",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:1:IsDomainOnly"] = "true",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:1:InstanceCount"] = "1",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:1:EventHandlerConfiguration"] = "EventHandlerConfigurationDomain",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:2:WorkerName"] = "Transaction Processor Projections",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:2:IncludeGroups"] = "Transaction Processor - Ordered",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:2:IgnoreGroups"] = "local-",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:2:Enabled"] = "true",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:2:InstanceCount"] = "1",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:2:IsOrdered"] = "true",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:2:IsDomainOnly"] = "false",
                    ["AppSettings:SubscriptionConfiguration:SubscriptionWorkers:2:EventHandlerConfiguration"] = "EventHandlerConfigurationOrdered",
                });
            }

            configuration.AddInMemoryCollection(new Dictionary<string, string?> {
                                                                                    ["HealthMonitoring:Service:Version"] =
                                                                                        Assembly.GetEntryAssembly()?.GetName().Version?.ToString() ?? "0.0.0.0"
                                                                                });

            // Add any other sources you want the endpoint to include here.

        });
        builder.Configuration.AddEnvironmentVariables();

        builder.WebHost.ConfigureTransactionProcessingHttps();


        IConfigurationRoot configuration = builder.Configuration;
        IWebHostEnvironment environment = builder.Environment;
        ConfigurationReader.Initialise(configuration);
        ConfigureSentry(builder, configuration, environment);

        builder.Host.ConfigureContainer<ServiceRegistry>((_, services) =>
        {
            ConfigureServices(services, configuration, environment);
        });

        WebApplication app = builder.Build();
        LogManager.Setup().LoadConfigurationFromFile("NLog.config");
        NLog.Logger logger = LogManager.GetLogger("TransactionProcessor");
        TransactionProcessing.Shared.Logger.Logger.Initialise(logger, "TransactionProcessor");
        configuration.LogConfiguration(Logger.LogWarning);
        StringSerialiser.Initialise(app.Services.GetRequiredService<IStringSerialiser>());
        TypeProvider.LoadDomainEventsTypeDynamically();
        LogTypeMappings();

        if (environment.IsDevelopment())
        {
            app.UseDeveloperExceptionPage();
        }

        app.UseMiddleware<TenantMiddleware>();
        app.AddRequestResponseLogging();
        app.AddExceptionHandler();
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseMetricServer();
        ConfigureEndpoints(app);
        app.PreWarm();
        TraceLoadedTokenAssemblies();
        app.UseApiDefaults();
        return app;
    }

    public static void ConfigureServices(ServiceRegistry services, IConfigurationRoot configuration, IWebHostEnvironment environment)
    {
        ConfigurationReader.Initialise(configuration);
        services.IncludeRegistry<MiscRegistry>();
        services.IncludeRegistry<MediatorRegistry>();
        services.IncludeRegistry(new RepositoryRegistry(configuration, environment));
        services.IncludeRegistry(new MiddlewareRegistry(configuration, environment));
        services.IncludeRegistry<DomainServiceRegistry>();
        services.IncludeRegistry<ClientRegistry>(new ClientRegistry(environment));
        services.IncludeRegistry(new OperatorRegistry(configuration, environment));
        services.IncludeRegistry<SerialiserRegistry>();
        services.IncludeRegistry(new DomainEventHandlerRegistry(configuration));
        services.AddMemoryCache();
        services.AddHostedService<AutoLogonWorkerService>();
    }

    private static void ConfigureLogging(WebApplicationBuilder builder)
    {
        builder.Logging.AddConsole();
        builder.Logging.AddNLog();
    }

    private static void ConfigureSentry(WebApplicationBuilder builder, IConfiguration configuration, IWebHostEnvironment environment)
    {
        IConfigurationSection sentrySection = configuration.GetSection("SentryConfiguration");
        if (sentrySection.Exists() && !environment.IsDevelopment())
        {
            builder.WebHost.UseSentry(options =>
            {
                options.Dsn = configuration["SentryConfiguration:Dsn"];
                options.SendDefaultPii = true;
                options.MaxRequestBodySize = RequestSize.Always;
                options.CaptureBlockingCalls = ConfigurationReader.GetValueOrDefault("SentryConfiguration", "CaptureBlockingCalls", false);
                options.IncludeActivityData = ConfigurationReader.GetValueOrDefault("SentryConfiguration", "IncludeActivityData", false);
                options.Release = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "unknown";
            });
        }
    }

    private static void ConfigureEndpoints(WebApplication app)
    {
        app.MapDomainEventEndpoints();
        app.MapHealthChecks("health", new HealthCheckOptions
        {
            Predicate = _ => true,
            ResponseWriter = TransactionProcessing.Shared.HealthChecks.HealthCheckMiddleware.WriteResponse
        });
        app.MapHealthChecks("healthui", new HealthCheckOptions
        {
            Predicate = _ => true,
            ResponseWriter = UIResponseWriter.WriteHealthCheckUIResponse
        });
        app.MapEstateEndpoints();
        app.MapMerchantEndpoints();
        app.MapContractEndpoints();
        app.MapOperatorEndpoints();
        app.MapFloatEndpoints();
        app.MapVoucherEndpoints();
        app.MapTransactionEndpoints();
        app.MapSettlementEndpoints();

    }

    private static void LogTypeMappings()
    {
        foreach (KeyValuePair<Type, string> type in TypeMap.Map)
        {
            Logger.LogInformation($"Type name {type.Value} mapped to {type.Key.Name}");
        }
    }

    private static void TraceLoadedTokenAssemblies()
    {
        foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies().Where(a => a.GetName().Name == "Microsoft.IdentityModel.Tokens"))
        {
            Console.WriteLine($"[Trace] Tokens Assembly: {assembly.Location} - Version: {assembly.GetName().Version}");
        }
    }
}
