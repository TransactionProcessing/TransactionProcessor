using Microsoft.Extensions.Hosting;
using System.Net.Http;
using TransactionProcessing.Shared.Middleware;
using TransactionProcessor.BusinessLogic.OperatorInterfaces.AgencyBanking;

namespace TransactionProcessor.Bootstrapper
{
    using BusinessLogic.OperatorInterfaces;
    using BusinessLogic.OperatorInterfaces.PataPawaPostPay;
    using BusinessLogic.OperatorInterfaces.PataPawaPrePay;
    using BusinessLogic.OperatorInterfaces.SafaricomPinless;
    using BusinessLogic.OperatorInterfaces.VoucherManagement;
    using Common;
    using Lamar;
    using Microsoft.AspNetCore.Hosting;
    using Microsoft.Extensions.Configuration;
    using Microsoft.Extensions.DependencyInjection;
    using PataPawaPostPay;
    using System;
    using System.Collections.Generic;
    using System.Diagnostics.CodeAnalysis;
    using System.ServiceModel;
    using System.Xml;

    /// <summary>
    /// 
    /// </summary>
    /// <seealso cref="Lamar.ServiceRegistry" />
    [ExcludeFromCodeCoverage]
    public class OperatorRegistry : ServiceRegistry
    {
        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="OperatorRegistry"/> class.
        /// </summary>
        public OperatorRegistry(IConfiguration configuration, IWebHostEnvironment environment)
        {
            List<String> autoLogonOperators = new();
            this.ConfigureOperator<SafaricomConfiguration>(configuration, autoLogonOperators, "Safaricom");
            PataPawaPostPaidConfiguration pataPawaPostPayConfiguration = this.ConfigureOperator<PataPawaPostPaidConfiguration>(configuration, autoLogonOperators, "PataPawaPostPay");
            this.ConfigureOperator<PataPawaPrePaidConfiguration>(configuration, autoLogonOperators, "PataPawaPrePay");
            this.ConfigureOperator<AgencyBankingConfiguration>(configuration, autoLogonOperators, "AgencyBanking");
            this.AddSingleton(new AutoLogonOperatorConfiguration(autoLogonOperators));
            this.AddSingleton(CreatePataPawaPostPayServiceClient(pataPawaPostPayConfiguration.Url, environment));

            this.For<HttpClient>().Use(_ =>
            {
                HttpClientHandler handler = new();
                if (environment.IsEnvironment("IntegrationTest")) {
                    handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
                }

                return new HttpClient(handler);
            }).Singleton();
            this.For<IOperatorProxy>().Add<SafaricomPinlessProxy>().Named("Safaricom").Singleton();
            this.For<IOperatorProxy>().Add<PataPawaPostPayProxy>().Named("PataPawaPostPay").Singleton();
            this.For<IOperatorProxy>().Add<PataPawaPrePayProxy>().Named("PataPawaPrePay").Singleton();
            this.For<IOperatorProxy>().Add<VoucherManagementProxy>().Named("Voucher").Singleton();
            this.For<IOperatorProxy>().Add<AgencyBankingProxy>().Named("AgencyBanking").Singleton();


            this.AddTransient<Func<PataPawaPostPayServiceClient, String, String, IPataPawaPostPayService>>(context =>
                (client, clientName,
                    url) =>
                {
                    var loggingConfig = context.GetService<IContainer>().GetInstance<RequestResponseMiddlewareLoggingConfig>();
                    client.Endpoint.SetTraceLogging(clientName, loggingConfig);
                    IPataPawaPostPayService channel =
                        client.ChannelFactory.CreateChannel(new EndpointAddress(url));
                    return channel;
                });
            

            this.AddTransient<Func<String, IOperatorProxy>>(context => operatorIdentifier => {
                                                                           return context.GetService<IContainer>().GetInstance<IOperatorProxy>(operatorIdentifier);
                                                                       });
        }

        private static PataPawaPostPayServiceClient CreatePataPawaPostPayServiceClient(String serviceUrl, IWebHostEnvironment environment)
        {
            if (Uri.TryCreate(serviceUrl, UriKind.Absolute, out Uri endpointUri) == false)
            {
                throw new InvalidOperationException("A valid absolute URL is required for the PataPawa PostPay service.");
            }

            BasicHttpBinding binding = new BasicHttpBinding
            {
                MaxBufferSize = int.MaxValue,
                ReaderQuotas = XmlDictionaryReaderQuotas.Max,
                MaxReceivedMessageSize = int.MaxValue,
                AllowCookies = true
            };

            if (endpointUri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase))
            {
                binding.Security.Mode = BasicHttpSecurityMode.None;
            }
            else if (endpointUri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            {
                binding.Security.Mode = BasicHttpSecurityMode.Transport;
            }
            else
            {
                throw new InvalidOperationException($"Unsupported URL scheme [{endpointUri.Scheme}] for the PataPawa PostPay service.");
            }

            PataPawaPostPayServiceClient serviceClient = new(binding, new EndpointAddress(endpointUri));
            if (environment.IsEnvironment("IntegrationTest"))
            {
                serviceClient.ClientCredentials.ServiceCertificate.SslCertificateAuthentication =
                    new System.ServiceModel.Security.X509ServiceCertificateAuthentication
                    {
                        CertificateValidationMode = System.ServiceModel.Security.X509CertificateValidationMode.None,
                        RevocationMode = System.Security.Cryptography.X509Certificates.X509RevocationMode.NoCheck
                    };
            }

            return serviceClient;
        }

        private T ConfigureOperator<T>(IConfiguration configuration, List<String> autoLogonOperators, String operatorId) where T : class {
            T configObject = (T)Activator.CreateInstance(typeof(T));

            configuration.GetSection($"OperatorConfiguration:{operatorId}").Bind(configObject);

            this.AddSingleton(configObject);

            BaseOperatorConfiguration cfg = configObject as BaseOperatorConfiguration;

            if (cfg.ApiLogonRequired) {
                autoLogonOperators.Add(operatorId);
            }

            return configObject;
        }

        #endregion
    }
}
