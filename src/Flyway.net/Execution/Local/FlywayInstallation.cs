using System.Runtime.InteropServices;
using System.Text;

namespace Flyway.net.Execution.Local;

/// <summary>
/// A Flyway command line extracted on this machine. Does what the official
/// <c>flyway</c> and <c>flyway.cmd</c> scripts do, so that no shell is needed.
/// </summary>
public sealed class FlywayInstallation
{
    internal const string MainClass = "org.flywaydb.commandline.Main";

    // The union of what the scripts of the distributions list: the Linux one has lib/mcp and lib/agents,
    // without which Flyway does not even start there. The one inside Flyway Desktop needs lib/opentelemetry.
    // A folder that does not exist is ignored by Java.
    internal static readonly string[] ClassPathFolders =
    {
        "lib", "lib/plugins", "lib/aad", "lib/mcp", "lib/agents", "lib/oracle_wallet",
        "lib/flyway", "lib/netty", "lib/opentelemetry",
        "drivers", "drivers/aws", "drivers/cassandra", "drivers/couchbase", "drivers/mongo",
    };

    private readonly Func<string, string?> _environment;

    /// <summary>Uses the installation in a folder.</summary>
    /// <param name="path">Folder where the Flyway command line was extracted.</param>
    /// <exception cref="DirectoryNotFoundException">The folder does not hold a Flyway installation.</exception>
    public FlywayInstallation(string path)
        : this(path, Environment.GetEnvironmentVariable)
    {
    }

    internal FlywayInstallation(string path, Func<string, string?> environment)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            throw new ArgumentException("The Flyway installation path is required.", nameof(path));
        }

        Path = System.IO.Path.GetFullPath(path);
        _environment = environment;

        if (!Directory.Exists(System.IO.Path.Combine(Path, "lib", "flyway")))
        {
            throw new DirectoryNotFoundException($"'{Path}' is not a Flyway installation: there is no 'lib/flyway' folder.");
        }
    }

    /// <summary>Full path of the installation folder.</summary>
    public string Path { get; }

    private static bool IsWindows => RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

    /// <summary>FLYWAY_JAVA_CMD, then the bundled JRE, then JAVA_HOME, then <c>java</c> from the PATH.</summary>
    public string JavaExecutable
    {
        get
        {
            var configured = _environment("FLYWAY_JAVA_CMD");

            if (!string.IsNullOrWhiteSpace(configured))
            {
                return configured!.Trim('"');
            }

            var executable = IsWindows ? "java.exe" : "java";
            var bundled = System.IO.Path.Combine(Path, "jre", "bin", executable);

            if (File.Exists(bundled))
            {
                return bundled;
            }

            var javaHome = _environment("JAVA_HOME");

            return string.IsNullOrWhiteSpace(javaHome)
                ? "java"
                : System.IO.Path.Combine(javaHome!.Trim('"'), "bin", executable);
        }
    }

    /// <summary>
    /// The script's class path, with CLASSPATH first. An unset CLASSPATH adds no entry:
    /// an empty one would make Java load classes from the working directory.
    /// </summary>
    public string ClassPath
    {
        get
        {
            var entries = ClassPathFolders
                .Select(folder => System.IO.Path.Combine(Path, folder.Replace('/', System.IO.Path.DirectorySeparatorChar), "*"));
            var inherited = _environment("CLASSPATH");

            if (!string.IsNullOrEmpty(inherited))
            {
                entries = new[] { inherited! }.Concat(entries);
            }

            return string.Join(System.IO.Path.PathSeparator.ToString(), entries);
        }
    }

    /// <summary>A variable of the environment Flyway inherits.</summary>
    internal string? Variable(string name) => _environment(name);

    /// <summary>
    /// Without a locale, Java on Linux reads arguments, environment variables and file names as ASCII, turning
    /// everything else into "?" without any error. Container images often have none.
    /// </summary>
    /// <returns>The variable to set to a UTF-8 locale, or null when a locale was chosen.</returns>
    internal static string? LocaleVariableToSet(Func<string, string?> environment)
    {
        var all = environment("LC_ALL");
        var effective = new[] { all, environment("LC_CTYPE"), environment("LANG") }
            .FirstOrDefault(value => !string.IsNullOrEmpty(value));

        if (effective is not (null or "C" or "POSIX"))
        {
            return null;
        }

        return string.IsNullOrEmpty(all) ? "LC_CTYPE" : "LC_ALL";
    }

    // As the scripts do: white space separates, except between double quotes, which are not part of the argument.
    private static IEnumerable<string> SplitArguments(string text)
    {
        var argument = new StringBuilder();
        var started = false;
        var quoted = false;

        foreach (var c in text)
        {
            if (c == '"')
            {
                quoted = !quoted;
                started = true;
            }
            else if (!quoted && c is ' ' or '\t' or '\r' or '\n')
            {
                if (started)
                {
                    yield return argument.ToString();
                }

                argument.Clear();
                started = false;
            }
            else
            {
                argument.Append(c);
                started = true;
            }
        }

        if (started)
        {
            yield return argument.ToString();
        }
    }

    /// <summary>Everything that goes before the Flyway arguments.</summary>
    internal IReadOnlyList<string> JavaArguments()
    {
        var arguments = new List<string>
        {
            "--enable-native-access=ALL-UNNAMED",
            "-XX:-UseBASE64Intrinsics",
            // The output is read as UTF-8, whatever the code page of the machine.
            "-Dstdout.encoding=UTF-8",
            "-Dstderr.encoding=UTF-8",
        };

        if (IsWindows || RuntimeInformation.IsOSPlatform(OSPlatform.OSX))
        {
            arguments.Add("-Djava.library.path=" + System.IO.Path.Combine(Path, "native"));
        }

        if (string.Equals(_environment("FLYWAY_USE_SYSTEM_PROXIES"), "true", StringComparison.OrdinalIgnoreCase))
        {
            arguments.Add("-Djava.net.useSystemProxies=true");
        }

        var extra = _environment("JAVA_ARGS");

        if (!string.IsNullOrWhiteSpace(extra))
        {
            arguments.AddRange(SplitArguments(extra!));
        }

        arguments.Add("-cp");
        arguments.Add(ClassPath);
        arguments.Add(MainClass);

        return arguments;
    }
}
