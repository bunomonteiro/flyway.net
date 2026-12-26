#if NETSTANDARD2_0
using System.Text;

namespace Flyway.net.Execution;

/// <summary>
/// netstandard2.0 has no ProcessStartInfo.ArgumentList, so the arguments are escaped here
/// following the rules that the Microsoft C runtime (and .NET on Unix) use to split them.
/// </summary>
internal static class CommandLine
{
    public static string Join(IEnumerable<string> arguments) => string.Join(" ", arguments.Select(Escape));

    private static string Escape(string argument)
    {
        if (argument.Length > 0 && argument.All(c => !char.IsWhiteSpace(c) && c != '"'))
        {
            return argument;
        }

        var escaped = new StringBuilder("\"");
        var backslashes = 0;

        foreach (var c in argument)
        {
            if (c == '\\')
            {
                backslashes++;
                continue;
            }

            // Backslashes are literal unless they come right before a quote.
            escaped.Append('\\', c == '"' ? (backslashes * 2) + 1 : backslashes).Append(c);
            backslashes = 0;
        }

        // Double the trailing ones so that they do not escape the closing quote.
        return escaped.Append('\\', backslashes * 2).Append('"').ToString();
    }
}
#endif
