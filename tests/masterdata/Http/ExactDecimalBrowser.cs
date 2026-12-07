using System.Diagnostics;
using System.Text.Json;

static class ExactDecimalBrowser
{
    public static bool Enabled => Environment.GetEnvironmentVariable("MYWHMS_BROWSER_SCRIPT") is not null;

    public static async Task Run(Uri address, string password, CancellationToken cancellationToken,
        string scriptVariable = "MYWHMS_BROWSER_SCRIPT", int? accountId = null, object? fixture = null)
    {
        var script = Environment.GetEnvironmentVariable(scriptVariable);
        if (script is null)
            return;

        var start = new ProcessStartInfo("node")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true
        };
        start.ArgumentList.Add(script);
        using var process = Process.Start(start) ?? throw new FixtureFailure("Could not launch browser acceptance.");
        try
        {
            await process.StandardInput.WriteAsync(JsonSerializer.Serialize(new { address, password, accountId, fixture }));
            process.StandardInput.Close();
            await process.WaitForExitAsync(cancellationToken);
            if (process.ExitCode != 0)
                throw new FixtureFailure($"{Path.GetFileName(script)} browser acceptance exited {process.ExitCode}.");
        }
        finally
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
            }
        }
    }
}
