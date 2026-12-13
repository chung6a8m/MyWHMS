using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.RegularExpressions;

namespace PostgresFixture;

internal sealed class ApplicationProcess : IAsyncDisposable
{
    private readonly Process process;
    private readonly Task output;
    private readonly Task error;
    private readonly Receipt receipt;
    public ProcessFact Fact { get; }
    public Uri? Address { get; }
    public bool HasExited => process.HasExited;

    private ApplicationProcess(Receipt receipt, string report, string label, string[] arguments,
        string? connection, string? dialect = null, bool child = false, Uri? address = null)
    {
        this.receipt = receipt;
        Address = address;
        var start = new ProcessStartInfo(Environment.ProcessPath!)
        {
            UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
            WorkingDirectory = Directory.GetCurrentDirectory(), CreateNoWindow = true
        };
        start.Environment.Clear();
        foreach (var name in new[] { "PATH", "HOME", "TEMP", "TMP", "TMPDIR", "SYSTEMROOT", "WINDIR", "USERPROFILE",
            "LOCALAPPDATA", "APPDATA", "DOTNET_ROOT", "DOTNET_ROOT_X64", "DOTNET_ROOT_ARM64" })
            if (Environment.GetEnvironmentVariable(name) is { } value) start.Environment[name] = value;
        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        start.Environment["POWERSHELL_TELEMETRY_OPTOUT"] = "1";
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        if (child) start.Environment["WHMS_PG_ADMIN_CONNECTION"] = Environment.GetEnvironmentVariable("WHMS_PG_ADMIN_CONNECTION");
        if (connection != null)
        {
            start.Environment["Data__Default__ConnectionString"] = connection;
            start.Environment["Data__Default__ProviderName"] = "Npgsql";
            if (dialect != null) start.Environment["Data__Default__Dialect"] = dialect;
            start.Environment["DOTNET_ENVIRONMENT"] = "Production";
            start.Environment["ASPNETCORE_ENVIRONMENT"] = "Production";
            start.Environment["DataProtection__FolderPath"] = Path.Combine(Directory.GetCurrentDirectory(), "pg-fixture-keys");
            start.Environment["BackgroundJobs__Enabled"] = "false";
            start.Environment["Logging__LogLevel__Default"] = "Warning";
        }
        Fact = new(label, Path.Combine(report, label + ".stdout.log"), Path.Combine(report, label + ".stderr.log"));
        receipt.Processes.Add(Fact);
        receipt.Save();
        process = Process.Start(start) ?? throw new InvalidOperationException("Unable to start " + label);
        Fact.Id = process.Id;
        output = Drain(process.StandardOutput, Fact.Stdout);
        error = Drain(process.StandardError, Fact.Stderr);
        receipt.Save();
    }
    private static async Task Drain(StreamReader input, string path)
    {
        await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
        await input.BaseStream.CopyToAsync(file);
    }
    public static ApplicationProcess Migration(Receipt receipt, string report, string label, string connection, string? dialect = null) =>
        new(receipt, report, label, ["MyWHMS.Web.dll", "migrate"], connection, dialect);
    public static ApplicationProcess Serve(Receipt receipt, string report, string label, string connection)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0); listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port; listener.Stop();
        var address = new Uri("http://127.0.0.1:" + port);
        return new(receipt, report, label, ["MyWHMS.Web.dll", "--urls", address.AbsoluteUri], connection, address: address);
    }
    public static ApplicationProcess FailureChild(Receipt receipt, string report, string childReport) =>
        new(receipt, report, "failure-child", ["exec", "--depsfile", "MyWHMS.Web.deps.json", "--runtimeconfig", "MyWHMS.Web.runtimeconfig.json",
            "PostgresFixture.dll", childReport, receipt.ArtifactSourceSha, receipt.FixtureSourceSha, "--disposable", "--failure-probe"], null, child: true);
    public async Task<int> Wait(CancellationToken token)
    {
        await process.WaitForExitAsync(token);
        await Task.WhenAll(output, error);
        Fact.ExitCode = process.ExitCode;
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
        if (!process.HasExited)
        {
            Fact.StoppedByFixture = true;
            process.Kill(entireProcessTree: true);
        }
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await Wait(deadline.Token);
        process.Dispose();
    }
}
