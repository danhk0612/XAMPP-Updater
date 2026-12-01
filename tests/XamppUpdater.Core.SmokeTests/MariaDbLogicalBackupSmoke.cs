using System.Diagnostics;
using System.Runtime.CompilerServices;
using XamppUpdater.Core.Services;

internal static class MariaDbLogicalBackupSmoke
{
    [ModuleInitializer]
    internal static void Run()
    {
        if (!MariaDbLogicalBackupService.IsAuthenticationFailure("ERROR 1045 (28000): Access denied for user 'root'@'localhost'"))
        {
            throw new InvalidOperationException("MariaDB authentication failure detection smoke test failed.");
        }

        if (MariaDbLogicalBackupService.IsAuthenticationFailure("Unknown option --example"))
        {
            throw new InvalidOperationException("MariaDB non-authentication error detection smoke test failed.");
        }

        var escaped = MariaDbLogicalBackupService.EscapeOptionFileValue("a\\b\"c");
        if (!string.Equals(escaped, "a\\\\b\\\"c", StringComparison.Ordinal))
        {
            throw new InvalidOperationException($"MariaDB option-file escaping smoke test failed: {escaped}");
        }

    }

    internal static async Task CheckFailedDumpWriteAsync()
    {
        var start = new ProcessStartInfo("powershell.exe")
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardOutput = true, RedirectStandardError = true
        };
        foreach (var argument in new[] { "-NoProfile", "-NonInteractive", "-Command",
            "$s=[Console]::OpenStandardOutput(); $b=[byte[]]::new(65536); while ($true) { $s.Write($b,0,$b.Length) }" })
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        using var output = new FullDiskStream();
        try
        {
            await MariaDbLogicalBackupService.CopyDumpOutputAsync(process, output, CancellationToken.None)
                .WaitAsync(TimeSpan.FromSeconds(20));
            throw new InvalidOperationException("Expected the dump write to fail.");
        }
        catch (IOException error) when (error.Message == FullDiskStream.Error && process.HasExited) { }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
    }

    private sealed class FullDiskStream : MemoryStream
    {
        public const string Error = "Synthetic disk full";
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken token = default)
            => ValueTask.FromException(new IOException(Error));
        public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken token)
            => Task.FromException(new IOException(Error));
    }
}
