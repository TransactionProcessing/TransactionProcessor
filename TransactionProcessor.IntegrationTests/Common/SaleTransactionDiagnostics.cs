using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using KurrentDB.Client;
using Microsoft.Data.SqlClient;
using TransactionProcessing.Shared.IntegrationTesting;

namespace TransactionProcessor.IntegrationTests.Common;

internal static class SaleTransactionDiagnostics
{
    public static async Task CaptureAsync(DockerHelper helper, string directory)
    {
        Directory.CreateDirectory(directory);
        var errors = new List<string>();
        var sourceEvents = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        async Task Capture(string name, Func<CancellationToken, Task> action)
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
            try { await action(timeout.Token); }
            catch (Exception ex) { errors.Add($"{name}: {ex.GetType().Name}: {ex.Message}"); }
        }

        await Capture("KurrentDB", async token =>
        {
            await using var client = new KurrentDBClient(helper.GetDiagnosticKurrentSettings());
            using var output = new StreamWriter(Path.Combine(directory, "kurrent-events.jsonl"));
            var read = client.ReadAllAsync(Direction.Backwards, Position.End, maxCount: 10000,
                resolveLinkTos: false, cancellationToken: token);
            await foreach (var item in read.WithCancellation(token))
            {
                var recorded = item.Event;
                if (recorded.EventStreamId.StartsWith("$", StringComparison.Ordinal)) continue;
                sourceEvents[recorded.EventId.ToString()] = recorded.EventType;
                await output.WriteLineAsync(JsonSerializer.Serialize(new
                {
                    eventId = recorded.EventId.ToString(),
                    stream = recorded.EventStreamId,
                    eventType = recorded.EventType,
                    revision = recorded.EventNumber.ToString(),
                    commitPosition = item.OriginalPosition?.CommitPosition
                }));
            }
        });

        await Capture("Subscription status", async token =>
        {
            var port = helper.GetHostPort(ContainerType.SubscriptionService)
                ?? throw new InvalidOperationException("Subscription service port unavailable.");
            using var handler = new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            };
            using var client = new HttpClient(handler);
            var response = await client.GetAsync($"https://127.0.0.1:{port}/subscriptions/status", token);
            var body = await response.Content.ReadAsStringAsync(token);
            await File.WriteAllTextAsync(Path.Combine(directory, "subscription-status.json"), body, token);
            response.EnsureSuccessStatusCode();
        });

        await Capture("Subscription SQL", async token =>
        {
            var inspect = new ProcessStartInfo("docker")
            {
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false
            };
            inspect.ArgumentList.Add("inspect");
            inspect.ArgumentList.Add("--format");
            inspect.ArgumentList.Add("{{(index (index .NetworkSettings.Ports \"1433/tcp\") 0).HostPort}}");
            inspect.ArgumentList.Add($"sqlserver{helper.TestId:N}");
            using var inspection = Process.Start(inspect) ?? throw new InvalidOperationException("Could not inspect SQL container.");
            var portText = await inspection.StandardOutput.ReadToEndAsync(token);
            await inspection.WaitForExitAsync(token);
            if (!int.TryParse(portText.Trim(), out var port))
                throw new InvalidOperationException("Could not find the SQL container's mapped port.");
            var credentials = Setup.SqlCredentials;
            var connectionString = new SqlConnectionStringBuilder
            {
                DataSource = $"127.0.0.1,{port}", InitialCatalog = "master",
                UserID = credentials.usename, Password = credentials.password,
                TrustServerCertificate = true, Encrypt = false, ConnectTimeout = 10
            };
            await using var connection = new SqlConnection(connectionString.ConnectionString);
            await connection.OpenAsync(token);
            await using (var findDatabase = new SqlCommand(
                "SELECT name FROM sys.databases WHERE name = 'CatchupServiceDatabase' OR name LIKE 'SubscriptionService%' ORDER BY CASE WHEN name = 'CatchupServiceDatabase' THEN 0 ELSE 1 END", connection))
            {
                var database = await findDatabase.ExecuteScalarAsync(token) as string
                    ?? throw new InvalidOperationException("SubscriptionService database not found.");
                await connection.ChangeDatabaseAsync(database, token);
            }
            var results = new Dictionary<string, List<Dictionary<string, object?>>>();
            foreach (var (name, sql) in new[]
            {
                ("checkpoints", "SELECT SubscriptionId, CommitPosition, PreparePosition, ProcessedCount, CheckpointReason FROM dbo.SubscriptionCheckpoints"),
                ("parked", "SELECT SubscriptionId, EventId, StreamName, EventType, FailureReason, AttemptCount, IsDeleted, ParkedAt FROM dbo.ParkedEvents"),
                ("attempts", "SELECT SubscriptionId, EventId, EventType, ResponseStatusCode, DeliveryAttempt, ProcessedAt, IsReplay FROM dbo.SubscriptionEventLogs")
            })
            {
                await using var command = new SqlCommand(sql, connection);
                await using var reader = await command.ExecuteReaderAsync(token);
                var rows = new List<Dictionary<string, object?>>();
                while (await reader.ReadAsync(token))
                {
                    var row = new Dictionary<string, object?>();
                    for (var i = 0; i < reader.FieldCount; i++)
                        row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
                    rows.Add(row);
                }
                results[name] = rows;
            }
            await File.WriteAllTextAsync(Path.Combine(directory, "subscription-sql.json"),
                JsonSerializer.Serialize(results, new JsonSerializerOptions { WriteIndented = true }), token);

            var parkedMatches = new List<object>();
            foreach (var row in results["parked"])
            {
                var id = row["EventId"]?.ToString() ?? String.Empty;
                parkedMatches.Add(new
                {
                    eventId = id,
                    sourceEventType = sourceEvents.GetValueOrDefault(id),
                    foundInCapturedKurrentEvents = sourceEvents.ContainsKey(id),
                    subscriptionId = row["SubscriptionId"],
                    failureReason = row["FailureReason"],
                    isDeleted = row["IsDeleted"]
                });
            }
            await File.WriteAllTextAsync(Path.Combine(directory, "event-correlation.json"),
                JsonSerializer.Serialize(parkedMatches, new JsonSerializerOptions { WriteIndented = true }), token);
        });

        async Task CaptureContainerLog(string containerName, string filename, CancellationToken token)
        {
            var start = new ProcessStartInfo("docker")
            {
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false
            };
            start.ArgumentList.Add("logs");
            start.ArgumentList.Add(containerName);
            using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start docker logs.");
            var stdout = process.StandardOutput.ReadToEndAsync(token);
            var stderr = process.StandardError.ReadToEndAsync(token);
            await process.WaitForExitAsync(token);
            await File.WriteAllTextAsync(Path.Combine(directory, filename),
                (await stdout) + Environment.NewLine + (await stderr), token);
        }

        await Capture("Subscription container log", token =>
            CaptureContainerLog(helper.GetDiagnosticSubscriptionContainerName(), "subscription-service.log", token));
        await Capture("Processor container log", token =>
            CaptureContainerLog($"transaction{helper.TestId:N}", "transaction-processor.log", token));

        if (errors.Count > 0)
            await File.WriteAllLinesAsync(Path.Combine(directory, "capture-errors.txt"), errors);
    }
}
