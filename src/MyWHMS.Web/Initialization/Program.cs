using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.CommandLine;
using Microsoft.Extensions.Configuration.EnvironmentVariables;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.Hosting;
using System.Linq;

namespace MyWHMS;

public class Program
{
    public static int Main(string[] args)
    {
        if (args.Length > 0 && args[0] == Attachments.AttachmentPdfProcess.Command)
            return Attachments.AttachmentPdfProcess.Run(args);

        if (new AppServices.DynamicDataGenerator().RunIf(args) is int dynamicDataExit)
            return dynamicDataExit;

        if (OperatingSystem.IsWindows() &&
            Environment.GetEnvironmentVariable("DOTNET_ENVIRONMENT") == Environments.Development &&
            args.Any(x => x.StartsWith("--LaptopTrial:LifetimeToken=", StringComparison.Ordinal)) &&
            Environment.GetEnvironmentVariable("LaptopTrial__LogDirectory") is { Length: > 0 } logDirectory)
            LaptopTrialLogging.RedirectConsole(logDirectory);

        using var host = CreateHostBuilder(args).Build();

        if (host.RunMigrationsIf(args) is int migrateExit)
            return migrateExit;

        host.Run();
        return 0;
    }

    public static IHostBuilder CreateHostBuilder(string[] args)
    {
        return Host.CreateDefaultBuilder(args)
            .ConfigureWebHostDefaults(webBuilder =>
            {
                webBuilder.UseSerenityStaticAssets();
                webBuilder.UseStartup<Startup>();
            })
            .ConfigureAppConfiguration((builderContext, config) =>
            {
                // Keep JSON settings below the host defaults for environment and command-line overrides.
                var overrides = config.Sources.FirstOrDefault(source =>
                    source is EnvironmentVariablesConfigurationSource { Prefix: null or "" } or CommandLineConfigurationSource);
                var index = overrides == null ? config.Sources.Count : config.Sources.IndexOf(overrides);
                config.Sources.Insert(index, new JsonConfigurationSource { Path = "appsettings.bundles.json" });
                config.Sources.Insert(index + 1, new JsonConfigurationSource { Path = "appsettings.machine.json", Optional = true });
            });
    }
}
