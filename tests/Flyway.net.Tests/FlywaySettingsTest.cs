using System.Reflection;

namespace Flyway.net.Tests;

public class FlywaySettingsTest
{
    [Fact]
    public void NothingSetSendsNothing()
    {
        Assert.Empty(new FlywaySettings().ToArguments());
    }

    /// <summary>So that a property added without being sent does not go unnoticed.</summary>
    [Fact]
    public void EveryPropertyButThePasswordBecomesAnArgument()
    {
        var properties = typeof(FlywaySettings).GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.Name != nameof(FlywaySettings.Password));

        foreach (var property in properties)
        {
            // JdbcProperties only goes along with an environment.
            var required = property.Name == nameof(FlywaySettings.JdbcProperties) ? "test" : null;
            var settings = new FlywaySettings { Environment = required };
            var before = required is null ? 0 : 1;
            property.SetValue(settings, Sample(property.PropertyType));

            Assert.True(settings.ToArguments().Count == before + 1, $"{property.Name} is not sent.");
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
        var arguments = new FlywaySettings
        {
            CleanDisabled = false,
            ConnectRetries = 3,
            Locations = new[] { "filesystem:a", "filesystem:b" },
            Placeholders = new Dictionary<string, string> { ["name"] = "a=b" },
            BaselineVersion = "1.2",
            Target = "latest",
            Table = string.Empty,
            Schemas = Array.Empty<string>(),
        }.ToArguments();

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
        var settings = new FlywaySettings { Password = "s3cret" };

        Assert.Empty(settings.ToArguments());
        Assert.DoesNotContain("s3cret", settings.ToString());
    }

    [Fact]
    public void AdditionalParametersAreSent()
    {
        var settings = new FlywaySettings
        {
            AdditionalParameters = new Dictionary<string, string> { ["cherryPick"] = "1" },
        };

        Assert.Equal(new[] { "-cherryPick=1" }, settings.ToArguments());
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
        var settings = new FlywaySettings
        {
            Url = "jdbc:x",
            Placeholders = new Dictionary<string, string> { ["name"] = "v" },
            AdditionalParameters = new Dictionary<string, string> { [name] = "v" },
        };

        Assert.Throws<ArgumentException>(() => settings.ToArguments());
    }

    [Fact]
    public void JdbcPropertiesGoToTheEnvironmentInUse()
    {
        var properties = new Dictionary<string, string> { ["ApplicationName"] = "x" };

        Assert.Equal(
            new[] { "-environments.test.jdbcProperties.ApplicationName=x", "-environment=test" },
            new FlywaySettings { Environment = "test", JdbcProperties = properties }.ToArguments());
        Assert.Throws<ArgumentException>(() => new FlywaySettings { JdbcProperties = properties }.ToArguments());
    }

    [Fact]
    public void CommaInAListIsRejected()
    {
        var settings = new FlywaySettings { Locations = new[] { "filesystem:a,b" } };

        Assert.Throws<ArgumentException>(() => settings.ToArguments());
    }
}
