using System.Reflection;

namespace Flyway.net.Tests;

public class FlywaySettingsTest
{
    [Fact]
    public void NothingSetSendsNothing()
    {
        // Arrange
        var settings = new FlywaySettings();

        // Act
        var arguments = settings.ToArguments();

        // Assert
        Assert.Empty(arguments);
    }

    /// <summary>So that a property added without being sent does not go unnoticed.</summary>
    [Fact]
    public void EveryPropertyButThePasswordBecomesAnArgument()
    {
        var properties = typeof(FlywaySettings).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.Name != nameof(FlywaySettings.Password));

        foreach (var property in properties)
        {
            // Arrange
            // JdbcProperties only goes along with an environment.
            var required = property.Name == nameof(FlywaySettings.JdbcProperties) ? "test" : null;
            var settings = new FlywaySettings { Environment = required };
            var before = required is null ? 0 : 1;
            property.SetValue(settings, Sample(property.PropertyType));

            // Act
            var arguments = settings.ToArguments();

            // Assert
            Assert.True(arguments.Count == before + 1, $"{property.Name} is not sent.");
        }
    }

    private static object Sample(Type type)
    {
        if (type == typeof(string)) return "x";
        if (type == typeof(bool?)) return true;
        if (type == typeof(int?)) return 1;
        if (type == typeof(IReadOnlyList<string>)) return new[] { "x" };
        return new Dictionary<string, string> { ["x"] = "y" };
    }

    [Fact]
    public void ValuesAreFormattedForFlyway()
    {
        // Arrange
        var settings = new FlywaySettings
        {
            CleanDisabled = false,
            ConnectRetries = 3,
            Locations = new[] { "filesystem:a", "filesystem:b" },
            Placeholders = new Dictionary<string, string> { ["name"] = "a=b" },
            BaselineVersion = "1.2",
            Target = "latest",
            Table = string.Empty,
            Schemas = Array.Empty<string>(),
        };

        // Act
        var arguments = settings.ToArguments();

        // Assert
        Assert.Equal(
            new[]
            {
                "-table=", "-locations=filesystem:a,filesystem:b", "-placeholders.name=a=b",
                "-connectRetries=3", "-target=latest", "-cleanDisabled=false", "-baselineVersion=1.2",
            }.OrderBy(a => a),
            arguments.OrderBy(a => a));
    }

    [Fact]
    public void PasswordIsNeitherAnArgumentNorPrinted()
    {
        // Arrange
        var settings = new FlywaySettings { Password = "s3cret" };

        // Act
        var arguments = settings.ToArguments();
        var printed = settings.ToString();

        // Assert
        Assert.Empty(arguments);
        Assert.DoesNotContain("s3cret", printed);
    }

    [Fact]
    public void NoIgnorePatternsAtAllIsSent()
    {
        // Arrange
        var settings = new FlywaySettings { IgnoreMigrationPatterns = [] };

        // Act
        var arguments = settings.ToArguments();

        // Assert
        Assert.Equal(["-ignoreMigrationPatterns="], arguments);
    }

    [Theory]
    [InlineData("placeholders")]
    [InlineData("jdbcProperties")]
    public void NameWithAnEqualsSignIsRejected(string setting)
    {
        // Arrange
        var map = new Dictionary<string, string> { ["a=b"] = "v" };
        var settings = setting == "placeholders"
            ? new FlywaySettings { Placeholders = map }
            : new FlywaySettings { Environment = "e", JdbcProperties = map };

        // Act & Assert
        Assert.Throws<ArgumentException>(() => settings.ToArguments());
    }

    [Fact]
    public void DebugIsAFlagWithoutAValue()
    {
        // Arrange
        var settings = new FlywaySettings { Debug = true };

        // Act
        var arguments = settings.ToArguments();

        // Assert
        Assert.Equal(["-X"], arguments);
    }

    [Fact]
    public void DebugTurnedOffSendsNothing()
    {
        // Arrange
        var settings = new FlywaySettings { Debug = false };

        // Act
        var arguments = settings.ToArguments();

        // Assert
        Assert.Empty(arguments);
    }

    [Fact]
    public void AdditionalParametersAreSent()
    {
        // Arrange
        var settings = new FlywaySettings
        {
            AdditionalParameters = new Dictionary<string, string> { ["cherryPick"] = "1" },
        };

        // Act
        var arguments = settings.ToArguments();

        // Assert
        Assert.Equal(new[] { "-cherryPick=1" }, arguments);
    }

    [Theory]
    [InlineData("url")]
    [InlineData("URL")]
    [InlineData("placeholders.name")]
    [InlineData("-target")]
    [InlineData("a=b")]
    [InlineData("")]
    public void AdditionalParametersCannotRepeatOrBeMalformed(string name)
    {
        // Arrange
        var settings = new FlywaySettings
        {
            Url = "jdbc:x",
            Placeholders = new Dictionary<string, string> { ["name"] = "v" },
            AdditionalParameters = new Dictionary<string, string> { [name] = "v" },
        };

        // Act & Assert
        Assert.Throws<ArgumentException>(() => settings.ToArguments());
    }

    [Fact]
    public void JdbcPropertiesGoToTheEnvironmentInUse()
    {
        // Arrange
        var settings = new FlywaySettings
        {
            Environment = "test",
            JdbcProperties = new Dictionary<string, string> { ["ApplicationName"] = "x" },
        };

        // Act
        var arguments = settings.ToArguments();

        // Assert
        Assert.Equal(new[] { "-environments.test.jdbcProperties.ApplicationName=x", "-environment=test" }, arguments);
    }

    [Fact]
    public void JdbcPropertiesNeedAnEnvironment()
    {
        // Arrange
        var settings = new FlywaySettings { JdbcProperties = new Dictionary<string, string> { ["ApplicationName"] = "x" } };

        // Act & Assert
        Assert.Throws<ArgumentException>(() => settings.ToArguments());
    }

    [Fact]
    public void CommaInAListIsRejected()
    {
        // Arrange
        var settings = new FlywaySettings { Locations = new[] { "filesystem:a,b" } };

        // Act & Assert
        Assert.Throws<ArgumentException>(() => settings.ToArguments());
    }
}
