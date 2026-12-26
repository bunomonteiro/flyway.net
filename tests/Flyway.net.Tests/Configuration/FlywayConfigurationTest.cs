using System.Reflection;
using Flyway.net.Configuration;

namespace Flyway.net.Tests.Configuration;

public class FlywayConfigurationTest
{
    /// <summary>Settings that do not belong to the [flyway] section of a file.</summary>
    private static readonly string[] NotInTheFile =
    [
        "Url", "User", "Password", "Driver", "Schemas", "ConnectRetries", "InitSql", "JdbcProperties",
        "ConfigFiles", "ConfigFileEncoding", "OutputFile", "Debug",
    ];

    private static object Sample(Type type)
    {
        if (type == typeof(string)) return "a \"b\" \\ ${env.C} é\nd";
        if (type == typeof(bool?)) return false;
        if (type == typeof(int?)) return 7;
        if (type == typeof(IReadOnlyList<string>)) return new[] { "a,b", "c d" };
        return new Dictionary<string, string> { ["a.b"] = "c", ["d e"] = "" };
    }

    private static IEnumerable<PropertyInfo> Properties(Type type) =>
        type.GetProperties(BindingFlags.Public | BindingFlags.Instance);

    [Fact]
    public void EverySettingSurvivesARoundTrip()
    {
        foreach (var property in Properties(typeof(FlywaySettings))
            .Where(p => !NotInTheFile.Contains(p.Name) && p.Name != nameof(FlywaySettings.AdditionalParameters)))
        {
            // Arrange
            var configuration = new FlywayConfiguration();
            var expected = Sample(property.PropertyType);
            property.SetValue(configuration.Settings, expected);

            // Act
            var actual = property.GetValue(FlywayConfiguration.Parse(configuration.ToToml()).Settings);

            // Assert
            Assert.Equivalent(expected, actual, strict: true);
        }
    }

    [Fact]
    public void EveryEnvironmentPropertySurvivesARoundTrip()
    {
        foreach (var property in Properties(typeof(FlywayEnvironment)))
        {
            // Arrange
            var environment = new FlywayEnvironment();
            var expected = Sample(property.PropertyType);
            property.SetValue(environment, expected);
            var configuration = new FlywayConfiguration();
            configuration.Environments["my env"] = environment;

            // Act
            var actual = property.GetValue(FlywayConfiguration.Parse(configuration.ToToml()).Environments["my env"]);

            // Assert
            Assert.Equivalent(expected, actual, strict: true);
        }
    }

    [Theory]
    [MemberData(nameof(MisplacedSettings))]
    public void SettingThatFlywayRejectsInTheFileIsNotWritten(string name)
    {
        // Arrange
        var property = typeof(FlywaySettings).GetProperty(name)!;
        var configuration = new FlywayConfiguration();
        property.SetValue(configuration.Settings, Sample(property.PropertyType));

        // Act
        var exception = Assert.Throws<ArgumentException>(() => configuration.ToToml());

        // Assert
        Assert.Contains(name, exception.Message);
    }

    public static TheoryData<string> MisplacedSettings() => new(NotInTheFile);

    [Fact]
    public void WritesTheSectionsThatFlywayExpects()
    {
        // Arrange
        var configuration = new FlywayConfiguration
        {
            Settings = new FlywaySettings
            {
                Environment = "local",
                Locations = ["filesystem:sql"],
                Placeholders = new Dictionary<string, string> { ["name"] = "value" },
                AdditionalParameters = new Dictionary<string, string> { ["sqlserver.kerberos.login.file"] = "x" },
            },
        };
        configuration.Environments["local"] = new FlywayEnvironment { Url = "jdbc:x", Schemas = ["a"] };

        // Act
        var toml = configuration.ToToml().Replace("\r\n", "\n");

        // Assert
        Assert.Contains("[flyway]\nenvironment = \"local\"\nlocations = [\"filesystem:sql\"]\n", toml);
        Assert.Contains("[flyway.placeholders]\nname = \"value\"\n", toml);
        Assert.Contains("[flyway.sqlserver.kerberos.login]\nfile = \"x\"\n", toml);
        Assert.Contains("[environments.local]\nurl = \"jdbc:x\"\nschemas = [\"a\"]\n", toml);
    }

    private const string Existing = """
        unknownAtRoot = 1

        [flyway]
        environment = "a"
        unknownKey = "kept"
        connectRetriesLater = 3
        locations = "filesystem:one, filesystem:two"
        lockRetryCount = "5"
        placeholders.a.b = "dotted"

        [flyway.check]
        majorTolerance = 2

        [environments.a]
        url = "jdbc:a"
        provisioner = "clean"

        [environments.a.flyway]
        table = "t"

        [environments.b]
        url = "jdbc:b"

        [redgateCompare]
        option = true
        """;

    [Fact]
    public void ReadsTheFormsFlywayAccepts()
    {
        // Act
        var settings = FlywayConfiguration.Parse(Existing).Settings;

        // Assert
        Assert.Equal(["filesystem:one", "filesystem:two"], settings.Locations);
        Assert.Equal(5, settings.LockRetryCount);
        Assert.Equal("dotted", settings.Placeholders!["a.b"]);
    }

    [Fact]
    public void KeepsWhatItDoesNotKnow()
    {
        // Arrange
        var configuration = FlywayConfiguration.Parse(Existing);
        configuration.Settings = configuration.Settings with { Table = "history" };
        configuration.Environments["a"] = configuration.Environments["a"] with { User = "me" };

        // Act
        var toml = configuration.ToToml();

        // Assert
        foreach (var kept in new[]
        {
            "unknownAtRoot = 1", "unknownKey = \"kept\"", "connectRetriesLater = 3", "majorTolerance = 2",
            "provisioner = \"clean\"", "[environments.a.flyway]", "[redgateCompare]", "option = true",
            // Untouched values keep the way they were written.
            "locations = \"filesystem:one, filesystem:two\"", "lockRetryCount = \"5\"",
            "table = \"history\"", "user = \"me\"",
        })
        {
            Assert.Contains(kept, toml);
        }
    }

    [Fact]
    public void RemovesWhatWasCleared()
    {
        // Arrange
        var configuration = FlywayConfiguration.Parse(Existing);
        configuration.Settings = configuration.Settings with { Locations = null, Placeholders = null };
        configuration.Environments.Remove("b");

        // Act
        var saved = FlywayConfiguration.Parse(configuration.ToToml());

        // Assert
        Assert.Null(saved.Settings.Locations);
        Assert.Null(saved.Settings.Placeholders);
        Assert.Equal(["a"], saved.Environments.Keys);
    }

    [Theory]
    [InlineData("[flyway")]
    [InlineData("flyway = 1")]
    [InlineData("[flyway]\ncleanDisabled = \"maybe\"")]
    [InlineData("[flyway]\nlockRetryCount = 1.5")]
    [InlineData("[flyway]\ntable = [\"a\"]")]
    [InlineData("[environments]\na = 1")]
    public void InvalidFilesAreRejected(string toml)
    {
        // Act & Assert
        Assert.Throws<FormatException>(() => FlywayConfiguration.Parse(toml));
    }

    [Theory]
    [InlineData("table")]
    [InlineData("url")]
    [InlineData("placeholders.a")]
    [InlineData("-x")]
    [InlineData("environments")]
    [InlineData("environments.dev.url")]
    [InlineData("connectRetriesInterval")]
    public void AdditionalParameterCannotTakeTheNameOfAProperty(string name)
    {
        // Arrange
        var configuration = new FlywayConfiguration
        {
            Settings = new FlywaySettings { AdditionalParameters = new Dictionary<string, string> { [name] = "v" } },
        };

        // Act & Assert
        Assert.Throws<ArgumentException>(() => configuration.ToToml());
    }

    [Theory]
    [InlineData("[flyway]\ncherryPick = [\"1\", \"2\"]")]
    public void AdditionalParameterReplacesAListOfTheFile(string toml)
    {
        // Arrange
        var configuration = FlywayConfiguration.Parse(toml);
        configuration.Settings = new FlywaySettings
        {
            AdditionalParameters = new Dictionary<string, string> { ["cherryPick"] = "3" },
        };

        // Act
        var saved = configuration.ToToml();

        // Assert
        Assert.Contains("cherryPick = ", saved);
        Assert.Contains("\"3\"", saved);
        Assert.DoesNotContain("\"1\"", saved);
    }

    [Theory]
    [InlineData("", "loggers", "slf4j,console")]
    [InlineData("[flyway]\nother = [\"old\"]", "other", "slf4j,console")]
    [InlineData("", "loggers", "slf4j, console ")]
    public void AdditionalParameterThatIsAListIsWrittenAsOne(string toml, string name, string value)
    {
        // Arrange
        var configuration = FlywayConfiguration.Parse(toml);
        configuration.Settings = new FlywaySettings
        {
            AdditionalParameters = new Dictionary<string, string> { [name] = value },
        };

        // Act
        var saved = configuration.ToToml();

        // Assert
        Assert.Matches(name + @" = \[\s*""slf4j"",\s*""console"",?\s*\]", saved);
    }

    [Theory]
    [InlineData("", "a", "a.b")]
    [InlineData("", "a.b", "a")]
    [InlineData("", "a.b.c", "A.B")]
    public void AdditionalParameterNamesThatOverlapAreRejected(string toml, string first, string second)
    {
        // Arrange
        var configuration = FlywayConfiguration.Parse(toml);
        configuration.Settings = new FlywaySettings
        {
            AdditionalParameters = new Dictionary<string, string> { [first] = "x", [second] = "y" },
        };

        // Act & Assert
        Assert.Throws<ArgumentException>(() => configuration.ToToml());
    }

    [Fact]
    public void AdditionalParameterUnderAValueOfTheFileIsRejected()
    {
        // Arrange
        var configuration = FlywayConfiguration.Parse("[flyway]\na = \"x\"");
        configuration.Settings = new FlywaySettings
        {
            AdditionalParameters = new Dictionary<string, string> { ["a.b"] = "y" },
        };

        // Act & Assert
        Assert.Throws<ArgumentException>(() => configuration.ToToml());
    }

    [Theory]
    [InlineData("[flyway.check]\na = \"1\"", "check")]
    [InlineData("[flyway.check]\na = \"1\"", "loggers.check")]
    [InlineData("[[flyway.check]]\na = \"1\"", "check")]
    public void AdditionalParameterDoesNotReplaceASectionOfTheFile(string toml, string name)
    {
        // Arrange
        var configuration = FlywayConfiguration.Parse(toml.Replace("flyway.check", "flyway." + name));
        configuration.Settings = new FlywaySettings
        {
            AdditionalParameters = new Dictionary<string, string> { [name] = "x" },
        };

        // Act & Assert
        Assert.Throws<ArgumentException>(() => configuration.ToToml());
    }

    [Fact]
    public void AConfigurationThatCouldNotBeSavedIsNotChanged()
    {
        // Arrange
        var configuration = new FlywayConfiguration
        {
            Settings = new FlywaySettings
            {
                AdditionalParameters = new Dictionary<string, string> { ["first"] = "1", ["url"] = "2" },
            },
        };
        Assert.Throws<ArgumentException>(() => configuration.ToToml());
        configuration.Settings = new FlywaySettings { Table = "t" };

        // Act
        var saved = configuration.ToToml();

        // Assert
        Assert.DoesNotContain("first", saved);
    }

    [Fact]
    public void SavesAndLoadsAFileWithoutByteOrderMark()
    {
        // Arrange
        var path = Path.Combine(Path.GetTempPath(), $"flyway-{Guid.NewGuid():N}.toml");
        var configuration = new FlywayConfiguration { Settings = new FlywaySettings { Table = "t" } };

        try
        {
            // Act
            configuration.Save(path);
            var loaded = FlywayConfiguration.Load(path);

            // Assert
            Assert.Equal((byte)'[', File.ReadAllBytes(path)[0]);
            Assert.Equal("t", loaded.Settings.Table);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void PasswordIsNotPrinted()
    {
        // Arrange
        var environment = new FlywayEnvironment { Password = "s3cret" };

        // Act
        var printed = environment.ToString();

        // Assert
        Assert.DoesNotContain("s3cret", printed);
    }
}
