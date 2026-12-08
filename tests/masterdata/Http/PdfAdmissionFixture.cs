using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using MyWHMS.Attachments;

internal static class PdfAdmissionFixture
{
    private const string WorkerCommand = "--pdf-admission-fixture-worker";
    private const string UploadRoute = "Attachments/WarehouseAttachment";
    private const string GrantRoute = "WarehouseSecurity/UserWarehouseGrant";
    private const string AcceptedName = "pdf-after-admission.pdf";
    private static readonly TimeSpan AdmissionBudget = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan WorkerBudget = TimeSpan.FromSeconds(10);
    private static readonly byte[] Pdf = WarehouseAttachmentMatrix.Pdf;

    internal static int? TryRun(string[] args)
    {
        if (args.Length == 0 || args[0] != WorkerCommand)
            return null;
        if (args.Length != 7 || args[2] != AttachmentPdfProcess.Command || !Directory.Exists(args[1]))
            return 2;

        string directory = args[1];
        string marker = Path.Combine(directory, "process");
        File.WriteAllText(marker + ".pending", Environment.ProcessId.ToString(CultureInfo.InvariantCulture));
        File.Move(marker + ".pending", marker);

        var elapsed = Stopwatch.StartNew();
        while (!File.Exists(Path.Combine(directory, "release")))
        {
            if (elapsed.Elapsed >= TimeSpan.FromSeconds(30))
                return 2;
            Thread.Sleep(20);
        }
        return AttachmentPdfProcess.Run(args[2..]);
    }

    internal static async Task Run(string database, string adminPassword, string actorPassword, int actorId, string ownerId,
        CancellationToken cancellationToken)
    {
        using var fixture = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var token = fixture.Token;
        using var gates = new WorkerGates();
        var hostDatabase = new SqlConnectionStringBuilder(database)
        {
            ApplicationName = "MyWHMS.PdfAdmissionFixture-" + Guid.NewGuid().ToString("N"),
            MaxPoolSize = 2,
            MinPoolSize = 0,
            ConnectTimeout = 3
        };
        var limiter = AttachmentPdfProcess.CreateLimiter();
        using var validator = new AttachmentPdfProcess(limiter, AdmissionBudget, WorkerBudget, gates.ConfigureWorker);
        using var host = MyWHMS.Program.CreateHostBuilder(["--urls", "http://127.0.0.1:0"])
            .ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Data:Default:ConnectionString"] = hostDatabase.ConnectionString,
                ["Data:Default:ProviderName"] = "Microsoft.Data.SqlClient",
                ["DataProtection:FolderPath"] = Path.Combine(gates.DirectoryName, "keys"),
                ["BackgroundJobs:Enabled"] = "false",
                ["Logging:LogLevel:Default"] = "None"
            }))
            .ConfigureServices((_, services) =>
            {
                services.RemoveAll<AttachmentPdfProcess>();
                services.AddSingleton(validator);
            })
            .Build();
        await host.StartAsync(token);
        try
        {
            string url = host.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            using var admin = new Session(new Uri(url), token);
            using var actor = new Session(new Uri(url), token);
            await admin.SignIn("/Account/Login", "admin", adminPassword);
            await actor.SignIn("/Account/Login", "masterdataviewer", actorPassword);
            actor.SetCulture("en");
            await using var connection = new SqlConnection(database);
            await connection.OpenAsync(token);
            long purchaseOrderId = long.Parse(ownerId, CultureInfo.InvariantCulture);
            var (warehouseId, grantId) = await ReadScope(connection, actorId, purchaseOrderId, token);
            string priorAttachments = await AttachmentSnapshot(connection, token);

            // Report the real queue counters only after the two OS workers have reached the fixture barrier.
            using var activeCancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
            using var queueCancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
            var active = Upload(actor, ownerId, "active-cancellation.pdf", activeCancellation.Token);
            var activeWorker = await gates.Next(token);
            var timedOut = Upload(actor, ownerId, "worker-timeout.pdf", token);
            var timedOutWorker = await gates.Next(token);
            var queued = Upload(actor, ownerId, "queue-cancellation.pdf", queueCancellation.Token);
            var queuedTimeout = Upload(actor, ownerId, "queue-timeout.pdf", token);
            await WaitForQueue(available: 0, waiting: 2);

            var refused = await Upload(actor, ownerId, "queue-full.pdf", token);
            CheckBusy(refused, "a full queue rejects another PDF with HTTP 503 and Retry-After");
            var independent = await admin.Post("MasterData/Warehouse/Retrieve", new { EntityId = warehouseId });
            Check("an independent database-backed warehouse request succeeds while two workers run and two requests wait",
                independent.Success && independent.Value.GetProperty("Entity").GetProperty("Id").GetInt32() == warehouseId &&
                limiter.GetStatistics() is { CurrentAvailablePermits: 0, CurrentQueuedCount: 2 } &&
                activeWorker.IsRunning && timedOutWorker.IsRunning, independent);

            await using (var transactions = new SqlCommand("""
                SELECT COUNT(*), COUNT(CASE WHEN open_transaction_count > 0 THEN 1 END)
                FROM sys.dm_exec_sessions WHERE program_name = @app
                """, connection))
            {
                transactions.Parameters.AddWithValue("@app", hostDatabase.ApplicationName);
                await using var pool = await transactions.ExecuteReaderAsync(token);
                Check("the constrained API pool holds no database transactions with both PDF workers at the barrier",
                    await pool.ReadAsync(token) && pool.GetInt32(0) is > 0 and <= 2 && pool.GetInt32(1) == 0);
            }

            queueCancellation.Cancel();
            await ObserveCancellation(queued, queueCancellation.Token);
            await WaitForQueue(available: 0, waiting: 1);
            Check("request cancellation removes its queued admission without starting another worker",
                activeWorker.IsRunning && timedOutWorker.IsRunning);
            CheckBusy(await queuedTimeout, "a queued PDF reaches its admission deadline with HTTP 503 and Retry-After");
            await WaitForQueue(available: 0, waiting: 0);

            activeCancellation.Cancel();
            await ObserveCancellation(active, activeCancellation.Token);
            await WaitForQueue(available: 1, waiting: 0);
            Check("an aborted request reaps its PDF worker and returns its permit", !activeWorker.IsRunning);
            var workerTimeout = (await timedOut).Reply;
            await WaitForQueue(available: 2, waiting: 0);
            Check("worker timeout returns HTTP 400 InvalidAttachment, reaps the worker and returns its permit",
                workerTimeout.Status == HttpStatusCode.BadRequest && workerTimeout.ErrorCode == "InvalidAttachment" &&
                !timedOutWorker.IsRunning, workerTimeout);
            Check("busy, aborted and timed-out requests leave attachment metadata and BLOBs unchanged",
                await AttachmentSnapshot(connection, token) == priorAttachments);

            var revokedUpload = Upload(actor, ownerId, "revoked-during-validation.pdf", token);
            var revokedWorker = await gates.Next(token);
            Check("the warehouse grant can be revoked while the actor's PDF worker waits",
                (await admin.Post(GrantRoute + "/Delete", new { EntityId = grantId })).Success);
            try
            {
                revokedWorker.Release();
                var revoked = (await revokedUpload).Reply;
                Check("the same session receives AttachmentUnavailable when its grant is revoked during validation",
                    !revoked.Success && revoked.ErrorCode == "AttachmentUnavailable", revoked);
                Check("the denied write leaves attachment metadata and BLOBs unchanged",
                    await AttachmentSnapshot(connection, token) == priorAttachments);
            }
            finally
            {
                var restored = await admin.Post(GrantRoute + "/Create", new
                {
                    Entity = new { UserId = actorId, WarehouseId = warehouseId, AllWarehouses = false }
                });
                Check("restore the fixture actor's warehouse grant", restored.Success, restored);
            }

            var acceptedUpload = Upload(actor, ownerId, AcceptedName, token);
            var acceptedWorker = await gates.Next(token);
            acceptedWorker.Release();
            var accepted = (await acceptedUpload).Reply;
            Check("the actor can upload a valid PDF after the queue drains and permissions are restored", accepted.Success, accepted);
            string id = accepted.Value.GetProperty("Id").GetString()!;
            using (var download = await actor.Get($"/Services/{UploadRoute}/Download?id={Uri.EscapeDataString(id)}"))
            {
                Check("the successful PDF downloads byte for byte", download.IsSuccessStatusCode &&
                    (await download.Content.ReadAsByteArrayAsync(token)).SequenceEqual(Pdf));
            }
            await using (var persisted = new SqlCommand("""
                SELECT PurchaseOrderId, Name, MediaType, Content FROM dbo.WarehouseAttachment WHERE Id = @id
                """, connection))
            {
                persisted.Parameters.AddWithValue("@id", Guid.Parse(id));
                await using var row = await persisted.ExecuteReaderAsync(token);
                Check("SQL persists the exact PDF bytes and expected owner and metadata",
                    await row.ReadAsync(token) && row.GetInt64(0) == purchaseOrderId && row.GetString(1) == AcceptedName &&
                    row.GetString(2) == "application/pdf" && row.GetFieldValue<byte[]>(3).SequenceEqual(Pdf));
            }
            var removed = await actor.Post(UploadRoute + "/Remove", new { Id = id });
            Check("clean up the successful PDF through the attachment endpoint", removed.Success, removed);
            await WaitForQueue(available: 2, waiting: 0);
            Check("cleanup restores the initial attachment metadata and BLOBs",
                await AttachmentSnapshot(connection, token) == priorAttachments && !acceptedWorker.IsRunning && !revokedWorker.IsRunning);
        }
        finally
        {
            // Aborting every open request also lets the production supervisor reap workers on an assertion failure.
            fixture.Cancel();
            using var shutdown = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            await host.StopAsync(shutdown.Token);
        }

        async Task WaitForQueue(int available, int waiting)
        {
            await WaitUntil(() => limiter.GetStatistics() is { } counts &&
                counts.CurrentAvailablePermits == available && counts.CurrentQueuedCount == waiting,
                $"the PDF limiter to have {available} available permits and {waiting} queued requests", token);
        }
    }

    private static async Task<(int WarehouseId, int GrantId)> ReadScope(SqlConnection connection, int actorId, long ownerId,
        CancellationToken token)
    {
        await using var command = new SqlCommand("""
            SELECT orders.WarehouseId, grants.Id
            FROM dbo.PurchaseOrder AS orders
            INNER JOIN dbo.UserWarehouseGrant AS grants ON grants.WarehouseId = orders.WarehouseId
            WHERE orders.Id = @owner AND grants.UserId = @actor AND grants.AllWarehouses = 0
            """, connection);
        command.Parameters.AddWithValue("@owner", ownerId);
        command.Parameters.AddWithValue("@actor", actorId);
        await using var row = await command.ExecuteReaderAsync(token);
        if (!await row.ReadAsync(token))
            throw new FixtureFailure("The PDF admission fixture requires a warehouse grant for the seeded purchase order.");
        return (row.GetInt32(0), row.GetInt32(1));
    }

    private static async Task<string> AttachmentSnapshot(SqlConnection connection, CancellationToken token)
    {
        await using var command = new SqlCommand("""
            SELECT COALESCE((
                SELECT Id, OwnerKind, OwnerId, Name, MediaType, Size, UploadedAtUtc,
                    CONVERT(varchar(64), HASHBYTES('SHA2_256', Content), 2) AS ContentDigest
                FROM dbo.WarehouseAttachment ORDER BY Id FOR JSON PATH
            ), N'[]')
            """, connection);
        return (string)(await command.ExecuteScalarAsync(token))!;
    }

    private static async Task<(Reply Reply, RetryConditionHeaderValue? RetryAfter)> Upload(
        Session session, string ownerId, string fileName, CancellationToken token)
    {
        using var form = new MultipartFormDataContent();
        var file = new ByteArrayContent(Pdf);
        file.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
        form.Add(new StringContent("PurchaseOrder"), "OwnerKind");
        form.Add(new StringContent(ownerId), "OwnerId");
        form.Add(file, "File", fileName);
        using var response = await session.PostForm(UploadRoute + "/Upload", form, token);
        var body = response.Content.Headers.ContentType?.MediaType == "application/json" ?
            await response.Content.ReadFromJsonAsync<JsonElement>(token) : default;
        return (new Reply(response.StatusCode, body), response.Headers.RetryAfter);
    }

    private static void CheckBusy((Reply Reply, RetryConditionHeaderValue? RetryAfter) response, string assertion)
    {
        Check(assertion, response.Reply.Status == HttpStatusCode.ServiceUnavailable &&
            response.Reply.ErrorCode == "AttachmentValidationBusy" &&
            response.RetryAfter?.Delta > TimeSpan.Zero, response.Reply);
    }

    private static async Task ObserveCancellation(Task upload, CancellationToken token)
    {
        try { await upload; }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
        throw new FixtureFailure("The cancelled PDF upload unexpectedly completed.");
    }

    private static async Task WaitUntil(Func<bool> condition, string expectation, CancellationToken token)
    {
        var elapsed = Stopwatch.StartNew();
        while (!condition())
        {
            if (elapsed.Elapsed >= TimeSpan.FromSeconds(5))
                throw new FixtureFailure("Timed out waiting for " + expectation + ".");
            await Task.Delay(20, token);
        }
    }

    private static void Check(string assertion, bool passed, Reply? reply = null)
    {
        string status = reply is null ? "" : $" (HTTP {(int)reply.Status}, code {reply.SafeErrorCode})";
        if (!passed)
            throw new FixtureFailure("FAIL F24-PDF-ADMISSION " + assertion + status);
        Console.WriteLine("PASS F24-PDF-ADMISSION " + assertion);
    }

    private sealed class WorkerGates : IDisposable
    {
        private readonly DirectoryInfo directory = Directory.CreateTempSubdirectory("mywhms-pdf-fixture-");
        private readonly Channel<WorkerGate> started = Channel.CreateUnbounded<WorkerGate>();

        internal string DirectoryName => directory.FullName;

        internal void ConfigureWorker(ProcessStartInfo start)
        {
            var gate = new WorkerGate(directory.CreateSubdirectory(Guid.NewGuid().ToString("N")).FullName);
            string[] arguments = start.ArgumentList.SkipWhile(argument => argument != AttachmentPdfProcess.Command).ToArray();
            string app = Path.GetDirectoryName(typeof(AttachmentPdfProcess).Assembly.Location)!;
            start.ArgumentList.Clear();
            foreach (string argument in new[]
            {
                "exec", "--depsfile", Path.Combine(app, "MyWHMS.Web.deps.json"),
                "--runtimeconfig", Path.Combine(app, "MyWHMS.Web.runtimeconfig.json"),
                typeof(PdfAdmissionFixture).Assembly.Location, WorkerCommand, gate.DirectoryName
            }.Concat(arguments))
                start.ArgumentList.Add(argument);
            started.Writer.TryWrite(gate);
        }

        internal async Task<WorkerGate> Next(CancellationToken token)
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(TimeSpan.FromSeconds(5));
            var gate = await started.Reader.ReadAsync(deadline.Token);
            await gate.WaitForProcess(token);
            return gate;
        }

        public void Dispose() => directory.Delete(recursive: true);
    }

    private sealed class WorkerGate(string directory)
    {
        private int processId;
        internal string DirectoryName => directory;

        internal bool IsRunning
        {
            get
            {
                try
                {
                    using var process = Process.GetProcessById(processId);
                    return !process.HasExited;
                }
                catch (ArgumentException) { return false; }
            }
        }

        internal async Task WaitForProcess(CancellationToken token)
        {
            string marker = Path.Combine(directory, "process");
            await WaitUntil(() => File.Exists(marker), "a real PDF worker to reach the test barrier", token);
            processId = int.Parse(await File.ReadAllTextAsync(marker, token), CultureInfo.InvariantCulture);
        }

        internal void Release() => File.WriteAllText(Path.Combine(directory, "release"), "");
    }
}
