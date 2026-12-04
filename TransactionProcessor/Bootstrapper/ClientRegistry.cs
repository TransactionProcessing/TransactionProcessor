using TransactionProcessing.Shared.EventStore.SubscriptionWorker;

namespace TransactionProcessor.Bootstrapper
{
    using TransactionProcessing.ClientProxyBase;
    using Lamar;
    using MessagingService.Client;
    using Microsoft.Extensions.DependencyInjection;
    using SecurityService.Client;
    using TransactionProcessing.Shared.General;
    using TransactionProcessing.Shared.Serialisation;
    using System;
    using System.Diagnostics.CodeAnalysis;
    using System.Net.Http;

    /// <summary>
    /// 
    /// </summary>
    /// <seealso cref="Lamar.ServiceRegistry" />
    [ExcludeFromCodeCoverage]
    public class ClientRegistry : ServiceRegistry
    {
        #region Constructors

        /// <summary>
        /// Initializes a new instance of the <see cref="ClientRegistry"/> class.
        /// </summary>
        public ClientRegistry()
        {
            this.AddHttpContextAccessor();
            Boolean httpClientIgnoreCertificateErrors =
                String.Equals(Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT"), "IntegrationTest", StringComparison.OrdinalIgnoreCase) &&
                ConfigurationReader.GetValueOrDefault<Boolean>("AppSettings",
                    "HttpClientIgnoreCertificateErrors", false);
            this.RegisterHttpClient<ISecurityServiceClient, SecurityServiceClient>(ignoreCertificateErrors: httpClientIgnoreCertificateErrors);
            this.RegisterHttpClient<IMessagingServiceClient, MessagingServiceClient>();

            this.AddSingleton<Func<String, String>>(serviceName => ConfigurationReader.GetBaseServerUri(serviceName).OriginalString);
        }

        #endregion
    }

    [ExcludeFromCodeCoverage]
    public class SerialiserRegistry : ServiceRegistry
    {
        public SerialiserRegistry()
        {
            this.AddSingleton<IStringSerialiser, SystemTextJsonSerializer>();
            this.AddSingleton<Func<Object, String>>(_ => obj => StringSerialiser.Serialise(obj));
            this.AddSingleton<Func<String, Type, Object>>(_ => (str, type) => StringSerialiser.DeserializeObject<Object>(str, type));

            var serialiserSettings  = SystemTextJsonSerializer.GetDefaultJsonSerializerOptions().AddModifier(JsonTypeInfoModifierExtensions.ForType<PersistentSubscriptionInfo>(typeInfo =>
            {
                typeInfo.RenameProperty<PersistentSubscriptionInfo>(x => x.StreamName, "eventStreamId");
            }));

            this.AddSingleton(serialiserSettings);
        }
    }
}
