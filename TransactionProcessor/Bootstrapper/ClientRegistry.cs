using TransactionProcessing.Shared.EventStore.SubscriptionWorker;

namespace TransactionProcessor.Bootstrapper
{
    using Lamar;
    using MessagingService.Client;
    using Microsoft.AspNetCore.Hosting;
    using Microsoft.Extensions.DependencyInjection;
    using Microsoft.Extensions.Hosting;
    using SecurityService.Client;
    using System;
    using System.Diagnostics.CodeAnalysis;
    using System.Net.Http;
    using TransactionProcessing.ClientProxyBase;
    using TransactionProcessing.Shared.General;
    using TransactionProcessing.Shared.Serialisation;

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
        public ClientRegistry(IWebHostEnvironment environment)
        {
            this.AddHttpContextAccessor();
            Boolean httpClientIgnoreCertificateErrors = environment.IsEnvironment("IntegrationTest");
            
            this.RegisterHttpClient<ISecurityServiceClient, SecurityServiceClient>(ignoreCertificateErrors: httpClientIgnoreCertificateErrors);
            this.RegisterHttpClient<IMessagingServiceClient, MessagingServiceClient>(ignoreCertificateErrors: httpClientIgnoreCertificateErrors);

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
