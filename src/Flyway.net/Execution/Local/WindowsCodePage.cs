using System.Runtime.InteropServices;

namespace Flyway.net.Execution.Local;

/// <summary>
/// The Java launcher receives its arguments in the ANSI code page of Windows. Characters outside
/// of it reach Flyway as something else, without any error, so they have to be detected beforehand.
/// </summary>
internal static class WindowsCodePage
{
    private const uint StringValue = 0x2;
    private const uint Utf8 = 65001;
    private const uint NoBestFitChars = 0x400;

    public static bool CanRepresent(string value)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows) || value.All(c => c < 128))
        {
            return true;
        }

        var codePage = SystemCodePage();

        if (codePage == Utf8)
        {
            return true;
        }

        var length = WideCharToMultiByte(
            codePage, NoBestFitChars, value, value.Length, null, 0, IntPtr.Zero, out var usedDefaultChar);

        return length > 0 && !usedDefaultChar;
    }

    // Java gets the code page of Windows. GetACP gives the one of this process, which its manifest can
    // change to UTF-8, so it only serves when the one of Windows cannot be read.
    private static uint SystemCodePage()
    {
        var localMachine = new IntPtr(unchecked((int)0x80000002));
        var data = new char[16];
        var size = data.Length * sizeof(char);
        var error = RegGetValueW(
            localMachine, @"SYSTEM\CurrentControlSet\Control\Nls\CodePage", "ACP", StringValue, IntPtr.Zero, data, ref size);

        return error == 0 && uint.TryParse(new string(data).TrimEnd('\0'), out var codePage) ? codePage : GetACP();
    }

    [DllImport("kernel32.dll")]
    private static extern uint GetACP();

    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
    private static extern int RegGetValueW(
        IntPtr key, string subKey, string name, uint flags, IntPtr type, [Out] char[] data, ref int size);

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
