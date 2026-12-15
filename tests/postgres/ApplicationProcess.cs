using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace PostgresFixture;

internal sealed record ApplicationArtifact(string Directory, string SourceSha, string AssemblySha256, string ManifestSha256)
{
    public string File(string name) => Path.Combine(Directory, name);
    public void Verify(string? expectedToolchainSourceSha = null)
    {
        ArtifactPreflight.PlainDirectory(Directory, existing: true);
        var manifest = Path.Combine(Path.GetDirectoryName(Directory)!, "publish-provenance.json");
        ArtifactPreflight.PlainFile(manifest);
        ArtifactPreflight.PlainFile(File("MyWHMS.Web.dll"));
        using var json = JsonDocument.Parse(System.IO.File.ReadAllText(manifest));
        VerifyIdentity(json.RootElement, Receipt.Hash(manifest), Receipt.Hash(File("MyWHMS.Web.dll")), expectedToolchainSourceSha);
        foreach (var name in new[] { "MyWHMS.Web.deps.json", "MyWHMS.Web.runtimeconfig.json" })
        {
            ArtifactPreflight.PlainFile(File(name));
            var entries = json.RootElement.GetProperty("files").EnumerateArray().Where(x => x.GetProperty("path").GetString() == name).ToArray();
            if (entries.Length != 1 || !string.Equals(entries[0].GetProperty("sha256").GetString(), Receipt.Hash(File(name)), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Application dependency/runtime context differs from its publication inventory.");
        }
    }
    internal void VerifyIdentity(JsonElement manifest, string manifestHash, string assemblyHash, string? expectedToolchainSourceSha = null)
    {
        if (!ArtifactPreflight.Hex(SourceSha, 40) || !ArtifactPreflight.Hex(AssemblySha256, 64) || !ArtifactPreflight.Hex(ManifestSha256, 64) ||
            !string.Equals(ManifestSha256, manifestHash, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(AssemblySha256, assemblyHash, StringComparison.OrdinalIgnoreCase) ||
            manifest.GetProperty("head").GetString() != SourceSha || manifest.GetProperty("schemaVersion").GetInt32() != 3)
            throw new InvalidOperationException("Application artifact source/assembly/manifest identity mismatch.");
        var context = manifest.GetProperty("buildContext");
        var inputs = context.GetProperty("inputs");
        if (inputs.GetProperty("sourceSha").GetString() != SourceSha ||
            inputs.GetProperty("buildProfile").GetProperty("name").GetString() != "Default" ||
            inputs.GetProperty("buildProperties").GetProperty("configuration").GetString() != "Release" ||
            !ArtifactPreflight.Hex(context.GetProperty("activeToolchainSourceSha").GetString(), 40) ||
            (expectedToolchainSourceSha != null && context.GetProperty("activeToolchainSourceSha").GetString() != expectedToolchainSourceSha))
            throw new InvalidOperationException("Application artifact effective source/profile identity mismatch.");
        var dll = manifest.GetProperty("files").EnumerateArray().Where(x => x.GetProperty("path").GetString() == "MyWHMS.Web.dll").ToArray();
        if (dll.Length != 1 || !string.Equals(dll[0].GetProperty("sha256").GetString(), assemblyHash, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Application assembly is not uniquely bound by its publication inventory.");
    }
}

internal sealed record ArtifactPlan(ApplicationArtifact Current, ApplicationArtifact? Baseline, string SourceRepository,
    string? BaselineSourceRepository, string? BaselineToolchainSourceRef, string CurrentPublishDirectory, string? BaselinePublishDirectory,
    string ScratchRoot, string ScratchPath, string ScratchToken, string FixtureAssemblySha256)
{
    internal void ValidateSelection(PostgresStage stage, PostgresCheckSet set)
    {
        if (!Enum.IsDefined(stage) || !Enum.IsDefined(set) || (stage == PostgresStage.PG01 && set != PostgresCheckSet.Full))
            throw new InvalidOperationException("Unknown artifact stage/check-set selection.");
        var needsBaseline = CatalogContract.NeedsBaseline(stage, set);
        if (needsBaseline != (Baseline != null) || needsBaseline != (BaselineSourceRepository != null) ||
            needsBaseline != (BaselinePublishDirectory != null) || needsBaseline != (BaselineToolchainSourceRef != null) ||
            (needsBaseline && !ArtifactPreflight.Hex(BaselineToolchainSourceRef, 40)))
            throw new InvalidOperationException("Baseline arguments must be complete and present only for PG02 Schema/Full.");
    }
    public void Verify(PostgresStage stage, PostgresCheckSet set, string report, string sourceSha)
    {
        ValidateSelection(stage, set);
        ArtifactPreflight.Layout(SourceRepository, BaselineSourceRepository, CurrentPublishDirectory, BaselinePublishDirectory, report, ScratchRoot);
        if (!ArtifactPreflight.Hex(ScratchToken, 32) || Path.GetFileName(ScratchPath) != "q" + ScratchToken[..12] ||
            !ArtifactPreflight.Same(Path.GetDirectoryName(ScratchPath)!, ScratchRoot))
            throw new InvalidOperationException("Fixture scratch must be the original owned direct child.");
        foreach (var path in new[] { SourceRepository, BaselineSourceRepository, CurrentPublishDirectory, BaselinePublishDirectory, ScratchRoot, ScratchPath }.OfType<string>())
            ArtifactPreflight.PlainDirectory(path, existing: true);
        ArtifactPreflight.PlainFile(Path.Combine(ScratchPath, ".qualification-scratch"));
        if (System.IO.File.ReadAllText(Path.Combine(ScratchPath, ".qualification-scratch")) != ScratchToken ||
            !ArtifactPreflight.Same(Current.Directory, Path.Combine(ScratchPath, "current", "published")) ||
            (Baseline != null && !ArtifactPreflight.Same(Baseline.Directory, Path.Combine(ScratchPath, "baseline", "published"))))
            throw new InvalidOperationException("Application copies are outside the admitted owned scratch layout.");
        if (Current.SourceSha != sourceSha || !ArtifactPreflight.Hex(FixtureAssemblySha256, 64) ||
            Receipt.Hash(typeof(Program).Assembly.Location) != FixtureAssemblySha256)
            throw new InvalidOperationException("Fixture/current artifact input identity mismatch.");
        Current.Verify();
        Baseline?.Verify(BaselineToolchainSourceRef);
    }
}

internal static class ArtifactPreflight
{
    private static StringComparison Comparison => OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
    public static bool Hex(string? value, int length) => value?.Length == length && value.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
    private static string Full(string value)
    {
        if (string.IsNullOrWhiteSpace(value) || !Path.IsPathFullyQualified(value)) throw new InvalidOperationException("An absolute fixture path is required.");
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(value));
    }
    public static bool Same(string left, string right) => string.Equals(Full(left), Full(right), Comparison);
    public static void Layout(string source, string? baselineSource, string publication, string? baselinePublication, string report, string scratch)
    {
        // This pure path gate runs before files, directories, processes or database mutation.
        List<string> paths = [source, publication, report, scratch];
        if (baselineSource != null && !Same(source, baselineSource)) paths.Add(baselineSource);
        if (baselinePublication != null) paths.Add(baselinePublication);
        var normalized = paths.Select(x => Full(x) + Path.DirectorySeparatorChar).ToArray();
        for (int i = 0; i < normalized.Length; i++)
            for (int j = i + 1; j < normalized.Length; j++)
                if (normalized[i].StartsWith(normalized[j], Comparison) || normalized[j].StartsWith(normalized[i], Comparison))
                    throw new InvalidOperationException("Fixture source/publication/report/scratch directories must be disjoint.");
    }
    public static void PlainDirectory(string path, bool existing = false)
    {
        var full = Full(path);
        if (existing && !System.IO.Directory.Exists(full)) throw new InvalidOperationException("Fixture directory is missing.");
        for (var parent = new DirectoryInfo(full); parent != null; parent = parent.Parent)
        {
            try
            {
                var attributes = System.IO.File.GetAttributes(parent.FullName);
                if (!attributes.HasFlag(FileAttributes.Directory) || attributes.HasFlag(FileAttributes.ReparsePoint))
                    throw new InvalidOperationException("Fixture paths must have plain unlinked directory components.");
            }
            catch (FileNotFoundException) { }
            catch (DirectoryNotFoundException) { }
        }
    }
    public static void PlainFile(string path)
    {
        PlainDirectory(Path.GetDirectoryName(path)!, existing: true);
        var attributes = System.IO.File.GetAttributes(path);
        if (attributes.HasFlag(FileAttributes.ReparsePoint) || attributes.HasFlag(FileAttributes.Directory))
            throw new InvalidOperationException("Fixture input must be a plain unlinked file.");
    }
}

internal sealed class ApplicationProcess : IAsyncDisposable
{
    private readonly Process process;
    private readonly Task output;
    private readonly Task error;
    private readonly Task drains;
    private readonly Receipt receipt;
    private readonly CancellationTokenSource drainCancellation = new();
    private readonly TimeSpan cleanupTimeout;
    private bool disposed;
    public ProcessFact Fact { get; }
    public Uri? Address { get; }
    public bool HasExited => process.HasExited;

    private ApplicationProcess(Receipt receipt, string report, string label, string[] arguments,
        string? connection, string? dialect = null, bool child = false, Uri? address = null,
        Func<StreamReader, string, CancellationToken, Task>? drain = null, TimeSpan? cleanupTimeout = null, ApplicationArtifact? artifact = null)
    {
        this.receipt = receipt;
        this.cleanupTimeout = cleanupTimeout ?? TimeSpan.FromSeconds(10);
        Address = address;
        artifact ??= receipt.CurrentArtifact ?? throw new InvalidOperationException("A verified current artifact is required before process creation.");
        artifact.Verify();
        var start = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            WorkingDirectory = artifact.Directory, CreateNoWindow = true
        };
        start.Environment.Clear();
        foreach (var pair in ChildEnvironment(child ? receipt.ExecutionIdentity : null, Environment.GetEnvironmentVariable))
            start.Environment[pair.Key] = pair.Value;
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        if (connection != null)
        {
            start.Environment["Data__Default__ConnectionString"] = connection;
            start.Environment["Data__Default__ProviderName"] = "Npgsql";
            if (dialect != null) start.Environment["Data__Default__Dialect"] = dialect;
            start.Environment["DOTNET_ENVIRONMENT"] = "Production";
            start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
            start.Environment["DataProtection__FolderPath"] = Path.Combine(artifact.Directory, "pg-fixture-keys");
            start.Environment["BackgroundJobs__Enabled"] = "false";
            start.Environment["Logging__LogLevel__Default"] = "Warning";
        }
        Fact = new(label, Path.Combine(report, label + ".stdout.log"), Path.Combine(report, label + ".stderr.log"));
        Fact.Artifact = artifact;
        Fact.WorkingDirectory = artifact.Directory;
        Fact.ContentRoot = connection == null ? null : artifact.Directory;
        Fact.ExecutionIdentity = child ? receipt.ExecutionIdentity : null;
        Fact.CleanupTimeoutMilliseconds = this.cleanupTimeout.TotalMilliseconds;
        receipt.Processes.Add(Fact);
        receipt.Save();
        process = Process.Start(start) ?? throw new InvalidOperationException("Unable to start " + label);
        Fact.Id = process.Id;
        drain ??= Drain;
        output = drain(process.StandardOutput, Fact.Stdout, drainCancellation.Token);
        error = drain(process.StandardError, Fact.Stderr, drainCancellation.Token);
        drains = Task.WhenAll(output, error);
        // A deadline may stop awaiting an uncooperative drain; observe any later fault without mutating a saved receipt.
        _ = drains.ContinueWith(task => { _ = task.Exception; }, CancellationToken.None,
            TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        receipt.Save();
    }
    internal static Dictionary<string, string> ChildEnvironment(FixtureExecutionIdentity? fixtureIdentity, Func<string, string?> read)
    {
        Dictionary<string, string> environment = new(StringComparer.Ordinal);
        foreach (var name in new[] { "PATH", "HOME", "TEMP", "TMP", "TMPDIR", "SYSTEMROOT", "WINDIR", "USERPROFILE",
            "LOCALAPPDATA", "APPDATA", "DOTNET_ROOT", "DOTNET_ROOT_X64", "DOTNET_ROOT_ARM64" })
            if (read(name) is { } value) environment.Add(name, value);
        environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        environment["POWERSHELL_TELEMETRY_OPTOUT"] = "1";
        environment["DOTNET_NOLOGO"] = "1";
        if (fixtureIdentity != null)
        {
            foreach (var pair in fixtureIdentity.Variables()) environment.Add(pair.Key, pair.Value);
            if (read("WHMS_PG_ADMIN_CONNECTION") is { } connection) environment.Add("WHMS_PG_ADMIN_CONNECTION", connection);
        }
        return environment;
    }
    internal static async Task Drain(StreamReader input, string path, CancellationToken token)
    {
        await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read, 1, useAsync: true);
        await input.BaseStream.CopyToAsync(file, token);
    }
    internal static string[] MigrationArguments(ApplicationArtifact artifact) => [artifact.File("MyWHMS.Web.dll"), "migrate"];
    public static ApplicationProcess Migration(Receipt receipt, string report, string label, ApplicationArtifact artifact, string connection, string? dialect = null) =>
        // Native RunMigrationsIf admits only the lone migrate argument. The verified working directory binds its content root.
        new(receipt, report, label, MigrationArguments(artifact), connection, dialect, artifact: artifact);
    public static ApplicationProcess Serve(Receipt receipt, string report, string label, ApplicationArtifact artifact, string connection)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop();
        var address = new Uri("http://127.0.0.1:" + port);
        return new(receipt, report, label, [artifact.File("MyWHMS.Web.dll"), "--contentRoot", artifact.Directory, "--urls", address.AbsoluteUri], connection, address: address, artifact: artifact);
    }
    public static ApplicationProcess FailureChild(Receipt receipt, string report, string childReport, bool cleanupFailure = false) =>
        new(receipt, report, cleanupFailure ? "cleanup-failure-child" : "failure-child",
            ["exec", "--depsfile", "MyWHMS.Web.deps.json", "--runtimeconfig", "MyWHMS.Web.runtimeconfig.json",
            typeof(Program).Assembly.Location, childReport, receipt.ArtifactSourceSha, receipt.FixtureSourceSha, "--disposable", "--failure-probe",
            "--stage", receipt.Stage.ToString(), "--check-set", receipt.CheckSet.ToString(), "--artifacts", receipt.ArtifactPlanPath!,
            .. (cleanupFailure ? new[] { "--process-cleanup-failure" } : [])], null, child: true);
    internal static ApplicationProcess KeyChild(Receipt receipt, string report, string culture) =>
        new(receipt, report, "lock-key-" + culture,
            ["exec", "--depsfile", "MyWHMS.Web.deps.json", "--runtimeconfig", "MyWHMS.Web.runtimeconfig.json",
            typeof(Program).Assembly.Location, "--pg03a-key-probe", culture], null);

    internal static ApplicationProcess Probe(Receipt receipt, string report, string label,
        Func<StreamReader, string, CancellationToken, Task> drain, TimeSpan cleanupTimeout) =>
        new(receipt, report, label, ["exec", "--depsfile", "MyWHMS.Web.deps.json", "--runtimeconfig", "MyWHMS.Web.runtimeconfig.json",
            typeof(Program).Assembly.Location, "--process-probe"], null, drain: drain, cleanupTimeout: cleanupTimeout);
    public async Task<int> Wait(CancellationToken token)
    {
        await process.WaitForExitAsync(token);
        Fact.ExitCode = process.ExitCode;
        await drains.WaitAsync(token);
        Fact.StdoutDrained = output.IsCompletedSuccessfully;
        Fact.StderrDrained = error.IsCompletedSuccessfully;
        receipt.Save();
        return process.ExitCode;
    }
    public async Task Ready(CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(60));
        using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, UseProxy = false }) { BaseAddress = Address };
        while (true)
        {
            if (process.HasExited) throw new InvalidOperationException($"Application exited during readiness: {await Wait(deadline.Token)}; see {Fact.Stderr}");
            try
            {
                using var response = await client.GetAsync("/Account/Login", deadline.Token);
                if (response.StatusCode != HttpStatusCode.OK) throw new InvalidOperationException("Login readiness returned HTTP " + (int)response.StatusCode);
                return;
            }
            catch (HttpRequestException ex) when (ex.HttpRequestError == HttpRequestError.ConnectionError)
            { await Task.Delay(200, deadline.Token); }
        }
    }
    public long[] SelectedVersions() => Regex.Matches(File.ReadAllText(Fact.Stdout), @"Selected migration (\d+):")
        .Select(x => long.Parse(x.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
    public async ValueTask DisposeAsync()
    {
        if (disposed) return;
        disposed = true;
        var elapsed = Stopwatch.StartNew();
        using var deadline = new CancellationTokenSource(cleanupTimeout);
        Fact.CleanupAttempted = true;
        try
        {
            if (!process.HasExited)
            {
                Fact.StoppedByFixture = true;
                process.Kill(entireProcessTree: true);
            }
        }
        catch (Exception ex) { CleanupFailure("termination", ex); }
        try { await Wait(deadline.Token); }
        catch (OperationCanceledException ex) when (deadline.IsCancellationRequested)
        { CleanupFailure("wait/drain deadline", new TimeoutException($"Process cleanup exceeded {cleanupTimeout.TotalMilliseconds} ms.", ex)); }
        catch (Exception ex) { CleanupFailure("wait/drain", ex); }
        finally
        {
            try { drainCancellation.Cancel(); }
            catch (Exception ex) { CleanupFailure("drain cancellation", ex); }
            try { if (process.HasExited) Fact.ExitCode = process.ExitCode; }
            catch (Exception ex) { CleanupFailure("exit observation", ex); }
            Fact.StdoutDrained = output.IsCompletedSuccessfully;
            Fact.StderrDrained = error.IsCompletedSuccessfully;
            try { process.Dispose(); }
            catch (Exception ex) { CleanupFailure("handle disposal", ex); }
            drainCancellation.Dispose();
            Fact.CleanupElapsedMilliseconds = elapsed.Elapsed.TotalMilliseconds;
        }
        // Cleanup is diagnostic-only here: never replace a scope body's original exception during await-using unwind.
    }
    private void CleanupFailure(string stage, Exception ex)
    {
        var failure = Receipt.Failure.From(new InvalidOperationException($"Process '{Fact.Label}' {stage} failed.", ex));
        Fact.CleanupFailures.Add(failure);
        receipt.CleanupFailures.Add(failure);
    }
}
