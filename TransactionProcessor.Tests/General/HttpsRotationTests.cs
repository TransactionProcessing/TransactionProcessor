#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace TransactionProcessor.Tests.General;

public class HttpsRotationTests
{
    [Fact]
    public async Task ReplacementRetainsActiveCertificateUntilValidAndPreservesExistingConnection()
    {
        string directory = Directory.CreateTempSubdirectory().FullName;
        string path = Path.Combine(directory, "server.pfx");
        const string password = "test-password";
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(45));
        try
        {
            using X509Certificate2 original = CreateCertificate(TimeSpan.FromMinutes(20));
            using X509Certificate2 renewed = CreateCertificate(TimeSpan.FromDays(2));
            File.WriteAllBytes(path, original.Export(X509ContentType.Pfx, password));

            WebApplicationBuilder builder = WebApplication.CreateBuilder();
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ServiceOptions:KestrelOptions:Path"] = path,
                ["ServiceOptions:KestrelOptions:Password"] = password
            });
            HttpsConfiguration.Configure(builder);
            builder.WebHost.ConfigureKestrel(options => options.Listen(IPAddress.Loopback, 0, endpoint => endpoint.UseHttps()));
            await using WebApplication app = builder.Build();
            app.MapGet("/", () => "ok");
            await app.StartAsync(timeout.Token);
            int port = new Uri(app.Urls.Single()).Port;

            using TcpClient existingClient = new();
            await existingClient.ConnectAsync(IPAddress.Loopback, port, timeout.Token);
            using SslStream existing = new(existingClient.GetStream(), false, (_, _, _, _) => true);
            await Authenticate(existing, timeout.Token);
            Assert.Equal(original.Thumbprint, existing.RemoteCertificate!.GetCertHashString());

            File.WriteAllText(path, "incomplete PFX");
            await Task.Delay(TimeSpan.FromSeconds(7), timeout.Token);
            Assert.Equal(original.Thumbprint, await GetThumbprint(port, timeout.Token));
            File.Delete(path);
            await Task.Delay(TimeSpan.FromSeconds(6), timeout.Token);
            Assert.Equal(original.Thumbprint, await GetThumbprint(port, timeout.Token));

            string replacement = Path.Combine(directory, "replacement.pfx");
            File.WriteAllBytes(replacement, renewed.Export(X509ContentType.Pfx, password));
            File.Move(replacement, path, true);
            while (await GetThumbprint(port, timeout.Token) != renewed.Thumbprint)
                await Task.Delay(TimeSpan.FromSeconds(1), timeout.Token);

            byte[] request = System.Text.Encoding.ASCII.GetBytes("GET / HTTP/1.1\r\nHost: localhost\r\nConnection: close\r\n\r\n");
            await existing.WriteAsync(request, timeout.Token);
            using StreamReader reader = new(existing);
            Assert.StartsWith("HTTP/1.1 200", await reader.ReadToEndAsync(timeout.Token));
            Assert.Equal(original.Thumbprint, existing.RemoteCertificate!.GetCertHashString());
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static X509Certificate2 CreateCertificate(TimeSpan lifetime)
    {
        using RSA key = RSA.Create(2048);
        CertificateRequest request = new("CN=localhost", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
        return request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.Add(lifetime));
    }

    private static Task Authenticate(SslStream stream, CancellationToken token) =>
        stream.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost = "localhost", AllowTlsResume = false }, token);

    private static async Task<string> GetThumbprint(int port, CancellationToken token)
    {
        using TcpClient client = new();
        await client.ConnectAsync(IPAddress.Loopback, port, token);
        using SslStream stream = new(client.GetStream(), false, (_, _, _, _) => true);
        await Authenticate(stream, token);
        return stream.RemoteCertificate!.GetCertHashString();
    }
}
