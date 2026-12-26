using System.Runtime.InteropServices;

namespace Flyway.net.Execution.Local;

/// <summary>
/// The Java launcher receives its arguments in the ANSI code page of Windows. Characters outside
/// of it reach Flyway as something else, without any error, so they have to be detected beforehand.
/// </summary>
internal static class WindowsCodePage
{
    private const uint Ansi = 0;
    private const uint Utf8 = 65001;
    private const uint NoBestFitChars = 0x400;

    public static bool CanRepresent(string value)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || value.All(c => c < 128) || GetACP() == Utf8)
        {
            return true;
        }

        var length = WideCharToMultiByte(
            Ansi, NoBestFitChars, value, value.Length, null, 0, IntPtr.Zero, out var usedDefaultChar);

        return length > 0 && !usedDefaultChar;
    }

    [DllImport("kernel32.dll")]
    private static extern uint GetACP();

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern int WideCharToMultiByte(
        uint codePage,
        uint flags,
        string wideChars,
        int wideCharCount,
        byte[]? multiByte,
        int multiByteCount,
        IntPtr defaultChar,
        [MarshalAs(UnmanagedType.Bool)] out bool usedDefaultChar);
}
