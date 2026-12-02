using KurrentDB.Client;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.IdentityModel.Logging;
using OpenIddict.Validation.AspNetCore;
using TransactionProcessing.ApiDefaults;
using TransactionProcessing.UnionResults.AspNetCore;
using TransactionProcessor.OpenApi;

namespace TransactionProcessor.Bootstrapper
{
    using HealthChecks.UI.Data;
    using HealthMonitoring.Client;
    using Lamar;
    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Diagnostics.HealthChecks;
    using Microsoft.Extensions.Hosting;
    using System;
    using System.Diagnostics.CodeAnalysis;
    using System.IO;
    using System.Net.Http;
    using System.Reflection;
    using System.Text.Json;
    using TransactionProcessing.Shared.Authorisation;
    using TransactionProcessing.Shared.EventStore.Extensions;
    using TransactionProcessing.Shared.Extensions;
    using TransactionProcessing.Shared.General;
    using TransactionProcessing.Shared.Serialisation;

    /// <summary>
    /// 
    /// </summary>
    /// <seealso cref="Lamar.ServiceRegistry" />
    [ExcludeFromCodeCoverage]
    public class MiddlewareRegistry : ServiceRegistry
    {
        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="MiddlewareRegistry"/> class.
        /// </summary>
        public MiddlewareRegistry(IConfiguration configuration, IWebHostEnvironment environment)
        {
            String connectionString = configuration.GetValue<String>("EventStoreSettings:ConnectionString");
            KurrentDBClientSettings eventStoreClientSettings = KurrentDBClientSettings.Create(connectionString);

            this.ConfigureHealthChecks(eventStoreClientSettings, environment);
            this.ConfigureAuthentication();
            this.ConfigureControllers();
            this.ConfigureMvc();
            this.ConfigureAuthorization();
            this.ConfigureJsonOptions();

            this.AddHealthMonitoringRegistration(configuration);
            this.AddApiDefaults(options => {
                options.Title = "Transaction Processor";
                options.Description = "API for all aspects of Transaction Processing and Estate Management";
            });
            this.AddUnionResults();
            this.ConfigureAll<OpenApiOptions>(options =>
                options.AddDocumentTransformer<DtoDocumentationTransformer>());
        }

        #endregion

        private String GetSecurityServiceConfigValue(String keyName) {
            return ConfigurationReader.GetValue("SecurityConfiguration", keyName);
        }

        #region Methods

        private void ConfigureAuthentication()
        {
            IdentityModelEventSource.ShowPII = true;
            this.AddAuthentication(options =>
            {
                options.DefaultScheme = OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme;
            });

            this.AddOpenIddict()
                .AddValidation(options =>
                {
                    // Same as your Authority
                    options.SetIssuer(new Uri(ConfigurationReader.GetValue("SecurityConfiguration", "Authority")));

                    // Enables discovery and HTTP backchannel support
                    options.UseSystemNetHttp()
                        .ConfigureHttpClientHandler(handler =>
                        {
                            // DEV ONLY: bypass all certificate errors
                            handler.ServerCertificateCustomValidationCallback =
                                HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
                        });

                    // Register the ASP.NET Core integration
                    options.UseAspNetCore();

                    // Optionally set expected audience(s):
                    options.AddAudiences(ConfigurationReader.GetValue("SecurityConfiguration", "ApiName"));

                });

            this.AddAuthorization();
        }

        private void ConfigureAuthorization()
        {
            this.AddClientCredentialsOnlyPolicy();
            this.AddClientCredentialsHandler();
        }

        private void ConfigureControllers()
        {
            this.AddControllers();
        }

        private void ConfigureHealthChecks(KurrentDBClientSettings eventStoreClientSettings, IWebHostEnvironment environment) {
            var healthChecks = this.AddHealthChecks()
                .AddEventStore(eventStoreClientSettings,
                    userCredentials: eventStoreClientSettings.DefaultCredentials,
                    name: "Eventstore",
                    failureStatus: HealthStatus.Unhealthy,
                    tags: new[] { "db", "eventstore" });

            if (environment.IsEnvironment("IntegrationTest")) {
                healthChecks.AddSecurityService(this.ApiEndpointHttpHandler);
            }
            else {
                healthChecks.AddSecurityService();
            }
        }

        private void ConfigureJsonOptions()
        {
            this.ConfigureHttpJsonOptions(options => {
                JsonSerializerConfiguration.ConfigureMinimalApi(options.SerializerOptions);
            });
        }

        private void ConfigureMvc()
        {
            Assembly assembly = this.GetType().GetTypeInfo().Assembly;
            this.AddMvcCore().AddApplicationPart(assembly).AddControllersAsServices();
        }

        /// <summary>
        /// APIs the endpoint HTTP handler.
        /// </summary>
        /// <param name="serviceProvider">The service provider.</param>
        /// <returns></returns>
        private HttpClientHandler ApiEndpointHttpHandler(IServiceProvider serviceProvider)
        {
            return new HttpClientHandler
                   {
                       ServerCertificateCustomValidationCallback = (message,
                                                                    cert,
                                                                    chain,
                                                                    errors) =>
                                                                   {
                                                                       return true;
                                                                   }
                   };
        }

        #endregion
    }

    [ExcludeFromCodeCoverage]
    public static class JsonSerializerConfiguration
    {
        public static void ConfigureMinimalApi(JsonSerializerOptions serializerOptions)
        {
            var defaultOptions = SystemTextJsonSerializer.GetDefaultJsonSerializerOptions();
            serializerOptions.PropertyNamingPolicy = defaultOptions.PropertyNamingPolicy;
            serializerOptions.DictionaryKeyPolicy = defaultOptions.DictionaryKeyPolicy;
            serializerOptions.ReferenceHandler = defaultOptions.ReferenceHandler;
            serializerOptions.WriteIndented = defaultOptions.WriteIndented;
            serializerOptions.Converters.Add(new DateTimeSpaceConverter());
        }
    }
}
