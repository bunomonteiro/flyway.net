using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Flyway.net.Execution;

/// <inheritdoc />
public sealed class ProcessRunner : IProcessRunner
{
    private static readonly Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

    // How long a cancelled run waits for a process that could not be ended.
    private static readonly TimeSpan KillGrace = TimeSpan.FromSeconds(5);

    /// <summary>Lets the tests follow the process they started.</summary>
    internal Action<int>? Started { get; set; }

    /// <summary>Lets the tests make ending the process fail.</summary>
    internal Action<Process> Terminate { get; set; } = KillTree;

    /// <inheritdoc />
    public async Task<FlywayExecutionResult> RunAsync(ProcessRequest request, CancellationToken cancellationToken = default)
    {
        if (request is null)
        {
            throw new ArgumentNullException(nameof(request));
        }

        cancellationToken.ThrowIfCancellationRequested();

        using var process = new Process { StartInfo = CreateStartInfo(request), EnableRaisingEvents = true };
        var exited = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        process.Exited += (_, _) => exited.TrySetResult(true);

        try
        {
            process.Start();
        }
        catch (Win32Exception exception)
        {
            throw new InvalidOperationException($"Could not start '{request.FileName}': {exception.Message}", exception);
        }

        Started?.Invoke(process.Id);

        // Nothing is ever written. Flyway would otherwise wait on the console for a password it was not given.
        process.StandardInput.BaseStream.Dispose();

        // Both pipes are drained while the process runs, so that neither can fill up and block it.
        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();

        var cancelled = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        var abandoned = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

        using (cancellationToken.Register(() =>
        {
            if (!Kill(process))
            {
                _ = Task.Delay(KillGrace).ContinueWith(_ => abandoned.TrySetResult(true), TaskScheduler.Default);
            }

            cancelled.TrySetResult(true);
        }))
        {
            await Task.WhenAny(exited.Task, abandoned.Task).ConfigureAwait(false);

            // A child of the process can hold the pipes after it ends, so waiting for them can be cancelled too.
            await Task.WhenAny(Task.WhenAll(output, error), cancelled.Task).ConfigureAwait(false);
        }

        cancellationToken.ThrowIfCancellationRequested();

        var standardOutput = await output.ConfigureAwait(false);
        var standardError = await error.ConfigureAwait(false);
        process.WaitForExit();

        return new FlywayExecutionResult(process.ExitCode, standardOutput, standardError);
    }

    private static ProcessStartInfo CreateStartInfo(ProcessRequest request)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = request.FileName,
            WorkingDirectory = request.WorkingDirectory ?? string.Empty,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Utf8,
            StandardErrorEncoding = Utf8,
        };

#if NETSTANDARD2_0
        startInfo.Arguments = CommandLine.Join(request.Arguments);
#else
        foreach (var argument in request.Arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }
#endif

        foreach (var variable in request.EnvironmentVariables)
        {
            if (variable.Value is null)
            {
                startInfo.Environment.Remove(variable.Key);
            }
            else
            {
                startInfo.Environment[variable.Key] = variable.Value;
            }
        }

        return startInfo;
    }

    private static void KillTree(Process process)
    {
#if NETSTANDARD2_0
        process.Kill();
#else
        process.Kill(entireProcessTree: true);
#endif
    }

    /// <returns>Whether the process and its descendants were told to end, or had already.</returns>
    private bool Kill(Process process)
    {
        try
        {
            Terminate(process);
        }
        catch (InvalidOperationException)
        {
            // The process has already exited.
        }
        catch (Win32Exception)
        {
            // The process is already terminating, or may not be ended.
            return false;
        }
        catch (AggregateException)
        {
            // The process or some of its descendants could not be ended.
            return false;
        }

        return true;
    }
}
