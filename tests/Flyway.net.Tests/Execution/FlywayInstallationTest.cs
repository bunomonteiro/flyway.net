using Flyway.net.Execution.Local;

namespace Flyway.net.Tests.Execution;

public sealed class FlywayInstallationTest : IDisposable
{
    private readonly FakeInstallation _folder = new();
    private readonly Dictionary<string, string> _environment = new();

    public void Dispose() => _folder.Dispose();

    private FlywayInstallation Installation() =>
        new(_folder.Path, name => _environment.TryGetValue(name, out var value) ? value : null);

    [Fact]
    public void FolderWithoutFlywayIsRejected()
    {
        Assert.Throws<DirectoryNotFoundException>(
            () => new FlywayInstallation(Path.Combine(_folder.Path, "missing")));
    }

    [Fact]
    public void ConfiguredJavaComesFirst()
    {
        _folder.AddBundledJava();
        _environment["FLYWAY_JAVA_CMD"] = "\"/opt/my java/bin/java\"";

        Assert.Equal("/opt/my java/bin/java", Installation().JavaExecutable);
    }

    [Fact]
    public void BundledJavaComesBeforeJavaHome()
    {
        var bundled = _folder.AddBundledJava();
        _environment["JAVA_HOME"] = "/opt/jdk";

        Assert.Equal(bundled, Installation().JavaExecutable);
    }

    [Fact]
    public void JavaHomeThenPath()
    {
        Assert.Equal("java", Installation().JavaExecutable);

        _environment["JAVA_HOME"] = "/opt/jdk";

        Assert.StartsWith(Path.Combine("/opt/jdk", "bin", "java"), Installation().JavaExecutable);
    }

    [Fact]
    public void UnsetClassPathAddsNoEmptyEntry()
    {
        var entries = Installation().ClassPath.Split(Path.PathSeparator);

        Assert.DoesNotContain(string.Empty, entries);
        Assert.Contains(Path.Combine(_folder.Path, "lib", "flyway", "*"), entries);
        Assert.Contains(Path.Combine(_folder.Path, "drivers", "*"), entries);
    }

    [Fact]
    public void InheritedClassPathComesFirst()
    {
        _environment["CLASSPATH"] = "extra.jar";

        Assert.Equal("extra.jar", Installation().ClassPath.Split(Path.PathSeparator)[0]);
    }

    [Fact]
    public void JavaArgsAndProxiesAreApplied()
    {
        _environment["JAVA_ARGS"] = "-Xmx256m  -Da=b";
        _environment["FLYWAY_USE_SYSTEM_PROXIES"] = "TRUE";

        var arguments = Installation().JavaArguments();

        Assert.Contains("-Xmx256m", arguments);
        Assert.Contains("-Da=b", arguments);
        Assert.Contains("-Djava.net.useSystemProxies=true", arguments);
        Assert.Equal("org.flywaydb.commandline.Main", arguments[arguments.Count - 1]);
    }

    [Theory]
    [InlineData(null, null, null, "LC_CTYPE")]
    [InlineData("", "", "C", "LC_CTYPE")]
    [InlineData(null, "POSIX", "pt_BR.UTF-8", "LC_CTYPE")]
    [InlineData("C", null, "pt_BR.UTF-8", "LC_ALL")]
    [InlineData(null, null, "pt_BR.UTF-8", null)]
    [InlineData(null, "C.UTF-8", null, null)]
    [InlineData("en_US.ISO-8859-1", "C", null, null)]
    public void ALocaleIsOnlyGivenWhenNoneWasChosen(string? all, string? ctype, string? lang, string? expected)
    {
        var variables = new Dictionary<string, string?> { ["LC_ALL"] = all, ["LC_CTYPE"] = ctype, ["LANG"] = lang };

        Assert.Equal(expected, FlywayInstallation.LocaleVariableToSet(name => variables[name]));
    }
}
