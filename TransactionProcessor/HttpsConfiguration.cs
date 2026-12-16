#nullable enable

using System.Collections.Generic;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using TransactionProcessing.CertificateDefaults;

namespace TransactionProcessor;

public static class HttpsConfiguration
{
    public static void Configure(WebApplicationBuilder builder)
    {
        // Enable the shared package's rotation support without changing deployment settings files.
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ServiceOptions:KestrelOptions:ReloadEnabled"] = "true"
        });
        builder.WebHost.ConfigureTransactionProcessingHttps();
    }
}
