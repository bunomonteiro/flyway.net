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
        // Act & Assert
        Assert.Throws<DirectoryNotFoundException>(
            () => new FlywayInstallation(Path.Combine(_folder.Path, "missing")));
    }

    [Fact]
    public void ConfiguredJavaComesFirst()
    {
        // Arrange
        _folder.AddBundledJava();
        _environment["FLYWAY_JAVA_CMD"] = "\"/opt/my java/bin/java\"";
        var installation = Installation();

        // Act
        var java = installation.JavaExecutable;

        // Assert
        Assert.Equal("/opt/my java/bin/java", java);
    }

    [Fact]
    public void BundledJavaComesBeforeJavaHome()
    {
        // Arrange
        var bundled = _folder.AddBundledJava();
        _environment["JAVA_HOME"] = "/opt/jdk";
        var installation = Installation();

        // Act
        var java = installation.JavaExecutable;

        // Assert
        Assert.Equal(bundled, java);
    }

    [Fact]
    public void WithoutJavaHomeJavaComesFromThePath()
    {
        // Arrange
        var installation = Installation();

        // Act
        var java = installation.JavaExecutable;

        // Assert
        Assert.Equal("java", java);
    }

    [Fact]
    public void JavaHomeComesBeforeThePath()
    {
        // Arrange
        _environment["JAVA_HOME"] = "/opt/jdk";
        var installation = Installation();

        // Act
        var java = installation.JavaExecutable;

        // Assert
        Assert.StartsWith(Path.Combine("/opt/jdk", "bin", "java"), java);
    }

    [Fact]
    public void UnsetClassPathAddsNoEmptyEntry()
    {
        // Arrange
        var installation = Installation();

        // Act
        var entries = installation.ClassPath.Split(Path.PathSeparator);

        // Assert
        Assert.DoesNotContain(string.Empty, entries);
        Assert.Contains(Path.Combine(_folder.Path, "lib", "flyway", "*"), entries);
        Assert.Contains(Path.Combine(_folder.Path, "drivers", "*"), entries);
    }

    [Fact]
    public void InheritedClassPathComesFirst()
    {
        // Arrange
        _environment["CLASSPATH"] = "extra.jar";
        var installation = Installation();

        // Act
        var entries = installation.ClassPath.Split(Path.PathSeparator);

        // Assert
        Assert.Equal("extra.jar", entries[0]);
    }

    [Fact]
    public void JavaArgsAndProxiesAreApplied()
    {
        // Arrange
        _environment["JAVA_ARGS"] = "-Xmx256m  -Da=b";
        _environment["FLYWAY_USE_SYSTEM_PROXIES"] = "TRUE";

        // Act
        var arguments = Installation().JavaArguments();

        // Assert
        Assert.Contains("-Xmx256m", arguments);
        Assert.Contains("-Da=b", arguments);
        Assert.Contains("-Djava.net.useSystemProxies=true", arguments);
        Assert.Equal("org.flywaydb.commandline.Main", arguments[arguments.Count - 1]);
    }

    [Fact]
    public void QuotedJavaArgsStayTogether()
    {
        // Arrange
        _environment["JAVA_ARGS"] = "-Dstore=\"C:\\Program Files\\store.jks\" \"-Dname=a b\" -Xmx1g";

        // Act
        var arguments = Installation().JavaArguments();

        // Assert
        Assert.Contains("-Dstore=C:\\Program Files\\store.jks", arguments);
        Assert.Contains("-Dname=a b", arguments);
        Assert.Contains("-Xmx1g", arguments);
    }

    [Fact]
    public void JavaArgsOfSeveralLinesAreSeparated()
    {
        // Arrange
        _environment["JAVA_ARGS"] = "-Xms256m\r\n-Xmx1g\n";

        // Act
        var arguments = Installation().JavaArguments();

        // Assert
        Assert.Contains("-Xms256m", arguments);
        Assert.Contains("-Xmx1g", arguments);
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
        // Arrange
        var variables = new Dictionary<string, string?> { ["LC_ALL"] = all, ["LC_CTYPE"] = ctype, ["LANG"] = lang };

        // Act
        var variable = FlywayInstallation.LocaleVariableToSet(name => variables[name]);

        // Assert
        Assert.Equal(expected, variable);
    }
}
