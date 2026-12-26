using System.Runtime.InteropServices;

namespace Flyway.net.Tests.Execution;

/// <summary>
/// Gives this process, and so the ones it starts without redirecting their input, a standard input
/// that stays open with nothing to read, until disposed.
/// </summary>
internal sealed class OpenInput : IDisposable
{
    private const int StandardInput = -10;

    private readonly IntPtr _previousHandle;
    private readonly int _previousDescriptor;
    private readonly int[] _pipe = new int[2];
    private readonly System.IO.Pipes.AnonymousPipeServerStream? _server;

    private OpenInput()
    {
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            _server = new System.IO.Pipes.AnonymousPipeServerStream(
                System.IO.Pipes.PipeDirection.Out, HandleInheritability.Inheritable);
            _previousHandle = GetStdHandle(StandardInput);
            SetStdHandle(StandardInput, _server.ClientSafePipeHandle.DangerousGetHandle());
        }
        else
        {
            _previousDescriptor = dup(0);
            if (_previousDescriptor < 0 || pipe(_pipe) != 0)
            {
                throw new InvalidOperationException("Could not create the pipe.");
            }

            dup2(_pipe[0], 0);
        }
    }

    public static OpenInput Replace() => new();

    public void Dispose()
    {
        if (_server is not null)
        {
            SetStdHandle(StandardInput, _previousHandle);
            _server.Dispose();
        }
        else
        {
            dup2(_previousDescriptor, 0);
            close(_previousDescriptor);
            close(_pipe[0]);
            close(_pipe[1]);
        }
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetStdHandle(int standardHandle);

    [DllImport("kernel32.dll")]
    private static extern bool SetStdHandle(int standardHandle, IntPtr handle);

    [DllImport("libc")]
    private static extern int dup(int descriptor);

    [DllImport("libc")]
    private static extern int dup2(int descriptor, int target);

    [DllImport("libc")]
    private static extern int pipe(int[] descriptors);

    [DllImport("libc")]
    private static extern int close(int descriptor);
}
