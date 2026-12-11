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
using System.Net.Http;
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
            configuration.AddConfigurationService(options => {
                string? configServiceUrl = Environment.GetEnvironmentVariable("CONFIG_SERVICE_URL");
                string baseAddress = string.IsNullOrWhiteSpace(configServiceUrl)
                    ? configuration["ConfigurationHost:BaseAddress"]!
                    : configServiceUrl;
                options.BaseAddress = new Uri(baseAddress);
                options.ServiceId = configuration["ConfigurationHost:ServiceId"]!;
                options.ApiKey = configuration["ConfigurationHost:ApiKey"]!;

                if (isIntegrationTest) {
                    options.HttpClient = new HttpClient(new HttpClientHandler {
                                                                                  ServerCertificateCustomValidationCallback = (message, cert, chain, errors) => true
                                                                              });
                }
            });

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
        app.MapConfigurationEndpoint(trackedProviders);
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
