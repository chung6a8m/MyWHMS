using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace MyWHMS.Attachments;

internal sealed record AttachmentPdfLimits(int Pages, int CrossReferenceEntries, int CrossReferenceSections)
{
    internal static AttachmentPdfLimits Default { get; } = new(5000, 100_000, 256);

    internal static AttachmentPdfLimits FromConfiguration(IConfiguration configuration)
    {
        var section = configuration.GetSection("WarehouseAttachments:Pdf");
        return new(
            Math.Clamp(section.GetValue(nameof(Pages), Default.Pages), 1, Default.Pages),
            Math.Clamp(section.GetValue(nameof(CrossReferenceEntries), Default.CrossReferenceEntries), 1, Default.CrossReferenceEntries),
            Math.Clamp(section.GetValue(nameof(CrossReferenceSections), Default.CrossReferenceSections), 1, Default.CrossReferenceSections));
    }
}

internal static class AttachmentPdfProcess
{
    internal const string Command = "validate-warehouse-attachment-pdf";
    private const int HeapBytes = 128 * 1024 * 1024;
    private const int Accepted = 0;
    private const int Rejected = 1;
    private const int Misconfigured = 2;
    private static readonly TimeSpan RequestBudget = TimeSpan.FromSeconds(5);
    private static readonly SemaphoreSlim Slots = new(2);

    internal static async Task<bool> ValidateAsync(byte[] bytes, AttachmentPdfLimits limits, ILogger logger,
        CancellationToken cancellationToken)
    {
        if (!await Slots.WaitAsync(RequestBudget, cancellationToken))
            throw new TimeoutException("No PDF validation process slot became available.");

        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(RequestBudget);
            using var process = Process.Start(StartInfo(bytes.Length, limits)) ??
                throw new InvalidOperationException("Could not start the PDF validation process.");
            var errorDrain = process.StandardError.BaseStream.CopyToAsync(Stream.Null);
            var receipt = process.StandardOutput.ReadToEndAsync();
            Task? send = null;
            string workerReceipt;
            try
            {
                send = process.StandardInput.BaseStream.WriteAsync(bytes.AsMemory(), deadline.Token).AsTask();
                await send.WaitAsync(deadline.Token);
                process.StandardInput.Close();
                await process.WaitForExitAsync(deadline.Token);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogDebug("PDF validation exceeded its process time budget.");
                return false;
            }
            catch (IOException) when (!cancellationToken.IsCancellationRequested)
            {
                logger.LogDebug("PDF validation process closed its input before it received the attachment.");
                return false;
            }
            finally
            {
                Stop(process);
                await process.WaitForExitAsync();
                if (send is not null)
                {
                    try { await send; }
                    catch (Exception error) when (error is IOException or OperationCanceledException) { }
                }
                await errorDrain;
                workerReceipt = await receipt;
            }

            logger.LogDebug("PDF validation process {ProcessId} exited {ExitCode}. {Receipt}", process.Id, process.ExitCode, workerReceipt.Trim());
            if (process.ExitCode == Misconfigured)
                throw new InvalidOperationException("The PDF validation process did not start with the expected limits.");
            return process.ExitCode == Accepted;
        }
        finally { Slots.Release(); }
    }

    private static void Stop(Process process)
    {
        if (!process.HasExited)
        {
            try { process.Kill(); }
            catch (InvalidOperationException) when (process.HasExited) { }
            catch (System.ComponentModel.Win32Exception) when (process.HasExited) { }
        }
    }

    private static ProcessStartInfo StartInfo(int length, AttachmentPdfLimits limits)
    {
        string assembly = typeof(AttachmentPdfProcess).Assembly.Location;
        string host = Environment.ProcessPath ?? throw new InvalidOperationException("The process host path is unavailable.");
        bool dotnetHost = Path.GetFileNameWithoutExtension(host).Equals("dotnet", StringComparison.OrdinalIgnoreCase);
        var start = new ProcessStartInfo
        {
            FileName = dotnetHost ? host : Path.Combine(AppContext.BaseDirectory, OperatingSystem.IsWindows() ? "MyWHMS.Web.exe" : "MyWHMS.Web"),
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardInputEncoding = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false)
        };
        if (dotnetHost)
            start.ArgumentList.Add(assembly);
        start.ArgumentList.Add(Command);
        foreach (int value in new[] { length, limits.Pages, limits.CrossReferenceEntries, limits.CrossReferenceSections })
            start.ArgumentList.Add(value.ToString(CultureInfo.InvariantCulture));

        // The parser child does not need application settings or database credentials.
        start.Environment.Clear();
        foreach (string name in new[] { "SystemRoot", "WINDIR", "DOTNET_ROOT", "DOTNET_ROOT_X64", "DOTNET_ROOT_ARM64" })
            if (Environment.GetEnvironmentVariable(name) is { } value)
                start.Environment[name] = value;
        start.Environment["DOTNET_gcServer"] = "0";
        start.Environment["DOTNET_GCHeapHardLimit"] = HeapBytes.ToString("X", CultureInfo.InvariantCulture);
        start.Environment["DOTNET_EnableDiagnostics"] = "0";
        return start;
    }

    internal static int Run(string[] args)
    {
        var defaults = AttachmentPdfLimits.Default;
        long heap = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes;
        if (args.Length != 5 || heap <= 0 || heap > HeapBytes ||
            !ReadLimit(args[1], WarehouseAttachments.MaxFileBytes, out int length) ||
            !ReadLimit(args[2], defaults.Pages, out int pages) ||
            !ReadLimit(args[3], defaults.CrossReferenceEntries, out int entries) ||
            !ReadLimit(args[4], defaults.CrossReferenceSections, out int sections))
            return Misconfigured;

        try
        {
            using var input = Console.OpenStandardInput();
            var bytes = new byte[length];
            input.ReadExactly(bytes);
            if (input.ReadByte() != -1)
                return Rejected;
            var outcome = AttachmentPdf.Validate(bytes, new(pages, entries, sections));
            using var process = Process.GetCurrentProcess();
            Console.WriteLine(FormattableString.Invariant($"outcome={outcome} heapLimitBytes={heap} peakWorkingSetBytes={process.PeakWorkingSet64}"));
            return outcome == AttachmentPdf.Outcome.Accepted ? Accepted : Rejected;
        }
        catch (IOException) { return Rejected; }
        catch (OutOfMemoryException) { return Rejected; }
    }

    private static bool ReadLimit(string text, int maximum, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value) && value > 0 && value <= maximum;
}
