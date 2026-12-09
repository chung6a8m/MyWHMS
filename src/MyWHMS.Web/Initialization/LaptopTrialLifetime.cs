using Microsoft.Extensions.Hosting;

namespace MyWHMS;

internal sealed class LaptopTrialLifetime(string token, IHostApplicationLifetime lifetime) : IHostedService, IDisposable
{
    private EventWaitHandle stopEvent;
    private RegisteredWaitHandle registration;

    public Task StartAsync(CancellationToken cancellationToken)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException();
        stopEvent = new EventWaitHandle(false, EventResetMode.ManualReset, "Local\\MyWhmsTrial-" + token,
            out var created);
        if (!created)
            throw new InvalidOperationException("The laptop trial shutdown event already exists.");

        registration = ThreadPool.RegisterWaitForSingleObject(stopEvent, (_, _) => lifetime.StopApplication(),
            null, Timeout.Infinite, executeOnlyOnce: true);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public void Dispose()
    {
        registration?.Unregister(null);
        stopEvent?.Dispose();
    }
}
