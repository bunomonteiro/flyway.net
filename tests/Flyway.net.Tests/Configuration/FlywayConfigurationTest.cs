using System.Reflection;
using Flyway.net.Configuration;

namespace Flyway.net.Tests.Configuration;

public class FlywayConfigurationTest
{
    /// <summary>Settings that do not belong to the [flyway] section of a file.</summary>
    private static readonly string[] NotInTheFile =
    [
        "Url", "User", "Password", "Driver", "Schemas", "ConnectRetries", "InitSql", "JdbcProperties",
        "ConfigFiles", "ConfigFileEncoding", "OutputFile",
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
            var configuration = new FlywayConfiguration();
            var expected = Sample(property.PropertyType);
            property.SetValue(configuration.Settings, expected);

            var actual = property.GetValue(FlywayConfiguration.Parse(configuration.ToToml()).Settings);

            Assert.Equivalent(expected, actual, strict: true);
        }
    }

    [Fact]
    public void EveryEnvironmentPropertySurvivesARoundTrip()
    {
        foreach (var property in Properties(typeof(FlywayEnvironment)))
        {
            var environment = new FlywayEnvironment();
            var expected = Sample(property.PropertyType);
            property.SetValue(environment, expected);
            var configuration = new FlywayConfiguration();
            configuration.Environments["my env"] = environment;

            var actual = property.GetValue(FlywayConfiguration.Parse(configuration.ToToml()).Environments["my env"]);

            Assert.Equivalent(expected, actual, strict: true);
        }
    }

    [Theory]
    [MemberData(nameof(MisplacedSettings))]
    public void SettingThatFlywayRejectsInTheFileIsNotWritten(string name)
    {
        var property = typeof(FlywaySettings).GetProperty(name)!;
        var configuration = new FlywayConfiguration();
        property.SetValue(configuration.Settings, Sample(property.PropertyType));

        var exception = Assert.Throws<ArgumentException>(() => configuration.ToToml());

        Assert.Contains(name, exception.Message);
    }

    public static TheoryData<string> MisplacedSettings() => new(NotInTheFile);

    [Fact]
    public void WritesTheSectionsThatFlywayExpects()
    {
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

        var toml = configuration.ToToml().Replace("\r\n", "\n");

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
        var settings = FlywayConfiguration.Parse(Existing).Settings;

        Assert.Equal(["filesystem:one", "filesystem:two"], settings.Locations);
        Assert.Equal(5, settings.LockRetryCount);
        Assert.Equal("dotted", settings.Placeholders!["a.b"]);
    }

    [Fact]
    public void KeepsWhatItDoesNotKnow()
    {
        var configuration = FlywayConfiguration.Parse(Existing);
        configuration.Settings = configuration.Settings with { Table = "history" };
        configuration.Environments["a"] = configuration.Environments["a"] with { User = "me" };

        var toml = configuration.ToToml();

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
        var configuration = FlywayConfiguration.Parse(Existing);
        configuration.Settings = configuration.Settings with { Locations = null, Placeholders = null };
        configuration.Environments.Remove("b");

        var saved = FlywayConfiguration.Parse(configuration.ToToml());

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
        Assert.Throws<FormatException>(() => FlywayConfiguration.Parse(toml));
    }

    [Theory]
    [InlineData("table")]
    [InlineData("url")]
    [InlineData("placeholders.a")]
    [InlineData("-x")]
    public void AdditionalParameterCannotTakeTheNameOfAProperty(string name)
    {
        var configuration = new FlywayConfiguration
        {
            Settings = new FlywaySettings { AdditionalParameters = new Dictionary<string, string> { [name] = "v" } },
        };

        Assert.Throws<ArgumentException>(() => configuration.ToToml());
    }

    [Fact]
    public void SavesAndLoadsAFileWithoutByteOrderMark()
    {
        var path = Path.Combine(Path.GetTempPath(), $"flyway-{Guid.NewGuid():N}.toml");

        try
        {
            new FlywayConfiguration { Settings = new FlywaySettings { Table = "t" } }.Save(path);

            Assert.Equal((byte)'[', File.ReadAllBytes(path)[0]);
            Assert.Equal("t", FlywayConfiguration.Load(path).Settings.Table);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void PasswordIsNotPrinted()
    {
        Assert.DoesNotContain("s3cret", new FlywayEnvironment { Password = "s3cret" }.ToString());
    }
}
