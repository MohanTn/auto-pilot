using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace AutoPilot.Cli.Infrastructure;

public sealed class ProcessRunner : IProcessRunner
{
    public async Task<ProcessResult> RunAsync(ProcessSpec spec, CancellationToken cancellationToken)
    {
        var psi = new ProcessStartInfo(ExecutableResolver.Resolve(spec.FileName))
        {
            UseShellExecute = false,
            WorkingDirectory = spec.WorkingDirectory ?? string.Empty,
            RedirectStandardOutput = !spec.Interactive,
            RedirectStandardError = !spec.Interactive,
            RedirectStandardInput = !spec.Interactive,
        };
        foreach (var arg in spec.Args)
        {
            psi.ArgumentList.Add(arg);
        }

        foreach (var (key, value) in spec.Environment ?? new Dictionary<string, string>())
        {
            psi.Environment[key] = value;
        }

        using var process = new Process { StartInfo = psi };
        var output = new StringBuilder();
        var gate = new object();
        if (!spec.Interactive)
        {
            process.OutputDataReceived += (_, e) => Append(e.Data);
            process.ErrorDataReceived += (_, e) => Append(e.Data);
        }

        // In interactive mode Ctrl+C belongs to the harness. Keep autopilot alive so it can audit the session end.
        ConsoleCancelEventHandler ignoreCancel = (_, e) => e.Cancel = true;
        if (spec.Interactive)
        {
            Console.CancelKeyPress += ignoreCancel;
        }

        try
        {
            try
            {
                process.Start();
            }
            catch (Win32Exception ex)
            {
                return new ProcessResult(127, $"failed to start '{spec.FileName}': {ex.Message}");
            }

            if (!spec.Interactive)
            {
                process.StandardInput.Close();
                process.BeginOutputReadLine();
                process.BeginErrorReadLine();
            }

            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            if (spec.Timeout is { } limit)
            {
                timeout.CancelAfter(limit);
            }

            try
            {
                await process.WaitForExitAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                process.Kill(entireProcessTree: true);
                cancellationToken.ThrowIfCancellationRequested();
                Append($"autopilot: timed out after {spec.Timeout}");
                return new ProcessResult(124, output.ToString());
            }

            return new ProcessResult(process.ExitCode, output.ToString());
        }
        finally
        {
            if (spec.Interactive)
            {
                Console.CancelKeyPress -= ignoreCancel;
            }
        }

        void Append(string? line)
        {
            if (line is null)
            {
                return;
            }

            lock (gate)
            {
                output.AppendLine(line);
            }
        }
    }
}
