using Flyway.net.Execution;
using Flyway.net.Results;

namespace Flyway.net.Tests.Results;

/// <summary>Reads documents captured from Flyway 13.15.0.</summary>
public class FlywayOutputParserTest
{
    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name + ".json"));

    private static T Parse<T>(string fixture, int exitCode = 0)
        where T : FlywayResult =>
        FlywayOutputParser.Parse<T>(new FlywayExecutionResult(exitCode, Fixture(fixture), string.Empty));

    private static FlywayException Fails<T>(string fixture, int exitCode = 1)
        where T : FlywayResult =>
        Assert.Throws<FlywayException>(() => Parse<T>(fixture, exitCode));

    [Fact]
    public void InfoWithPendingMigrationsHasNullsWhereFlywayLeavesEmpty()
    {
        var info = Parse<InfoResult>("info-pending");

        Assert.True(info.AllSchemasEmpty);
        Assert.Null(info.SchemaName);
        Assert.Null(info.SchemaVersion);
        Assert.Equal("13.15.0", info.FlywayVersion);
        Assert.Equal("probe", info.Database);

        var versioned = info.Migrations[0];
        Assert.Equal("1", versioned.Version);
        Assert.Equal("Pending", versioned.State);
        Assert.Null(versioned.InstalledOn);
        Assert.Null(versioned.InstalledBy);

        var repeatable = info.Migrations[1];
        Assert.Equal("Repeatable", repeatable.Category);
        Assert.Null(repeatable.Version);
        Assert.Null(repeatable.Undoable);
    }

    [Fact]
    public void InfoWithAppliedMigrations()
    {
        var info = Parse<InfoResult>("info-applied");

        Assert.Equal("1", info.SchemaVersion);
        Assert.Equal("postgres", info.Migrations[0].InstalledBy);
        Assert.Equal(7, info.Migrations[0].ExecutionTime);
        Assert.Equal(TimeSpan.Zero, info.Migrations[0].InstalledOn!.Value.Offset);
        Assert.Equal(2026, info.Migrations[0].InstalledOn!.Value.Year);
    }

    [Fact]
    public void Migrate()
    {
        var result = Parse<MigrateResult>("migrate-success");

        Assert.True(result.Success);
        Assert.Equal(2, result.MigrationsExecuted);
        Assert.Null(result.InitialSchemaVersion);
        Assert.Equal("1", result.TargetSchemaVersion);
        Assert.Equal("/flyway/sql/V1__create_person.sql", result.Migrations[0].Filepath);
        Assert.Null(result.Migrations[1].Version);
    }

    [Fact]
    public void MigrateWithNothingToDo()
    {
        var result = Parse<MigrateResult>("migrate-nothing");

        Assert.True(result.Success);
        Assert.Empty(result.Migrations);
        Assert.Null(result.TargetSchemaVersion);
    }

    [Fact]
    public void FailedMigrationCarriesTheErrorAndThePartialResult()
    {
        var exception = Fails<MigrateResult>("migrate-failed");

        Assert.Equal(1, exception.ExitCode);
        Assert.Equal("FAILED_VERSIONED_MIGRATION", exception.ErrorCode);
        Assert.Equal("42601", exception.SqlState);
        Assert.Equal(1, exception.Error!.LineNumber);
        Assert.Equal("/flyway/sql/V2__broken.sql", exception.Error.Path);
        var partial = Assert.IsType<MigrateResult>(exception.PartialResult);
        Assert.False(partial.Success);
        Assert.Equal("1", partial.InitialSchemaVersion);
    }

    [Theory]
    [InlineData("migrate-validation-failed", "VALIDATE_ERROR")]
    [InlineData("connection-failed", "DB_CONNECTION")]
    [InlineData("unknown-parameter", "CONFIGURATION")]
    [InlineData("clean-disabled", "ERROR")]
    [InlineData("baseline-failed", "ERROR")]
    public void ErrorOnlyDocumentsHaveNoPartialResult(string fixture, string errorCode)
    {
        var exception = Fails<MigrateResult>(fixture);

        Assert.Equal(errorCode, exception.ErrorCode);
        Assert.Null(exception.PartialResult);
        Assert.False(exception.RequiresRedgateEdition);
        Assert.Equal(exception.Error!.Message, exception.Message);
    }

    [Theory]
    [InlineData("redgate-only")]
    [InlineData("redgate-only-oss")]
    public void PaidFeatureIsRecognisedByTheExitCode(string fixture)
    {
        var exception = Fails<MigrateResult>(fixture, exitCode: 35);

        Assert.True(exception.RequiresRedgateEdition);
    }

    [Fact]
    public void FailedValidationIsAResult()
    {
        var result = Parse<ValidateResult>("validate-failed");

        Assert.False(result.ValidationSuccessful);
        Assert.Equal("VALIDATE_ERROR", result.ErrorDetails!.ErrorCode);
        var invalid = Assert.Single(result.InvalidMigrations);
        Assert.Equal("1", invalid.Version);
        Assert.Equal("CHECKSUM_MISMATCH", invalid.ErrorDetails!.ErrorCode);
    }

    [Fact]
    public void SuccessfulValidation()
    {
        var result = Parse<ValidateResult>("validate-success");

        Assert.True(result.ValidationSuccessful);
        Assert.Equal(2, result.ValidateCount);
        Assert.Null(result.ErrorDetails);
        Assert.Null(result.AllErrorMessages);
    }

    [Fact]
    public void RepairBaselineCleanAndTestConnection()
    {
        Assert.Equal("1", Assert.Single(Parse<RepairResult>("repair").MigrationsAligned).Version);

        var baseline = Parse<BaselineResult>("baseline-success");
        Assert.True(baseline.SuccessfullyBaselined);
        Assert.Equal("1", baseline.BaselineVersion);

        Assert.Equal(new[] { "public" }, Parse<CleanResult>("clean-success").SchemasCleaned);
        Assert.Equal(new[] { "Flyway" }, Parse<TestConnectionResult>("testconnection").SuccessfulConnections);
    }

    [Fact]
    public void DocumentOfAnotherCommandIsRejected()
    {
        var exception = Assert.Throws<FlywayException>(() => Parse<MigrateResult>("info-pending"));

        Assert.Null(exception.Error);
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(0, "[1]")]
    [InlineData(0, "{}")]
    [InlineData(0, "{\"operation\": 1}")]
    [InlineData(1, "Exception in thread \"main\" java.lang.NoClassDefFoundError")]
    public void UnreadableOutputThrowsWithoutThePassword(int exitCode, string output)
    {
        const string password = "p@ss \"word\"";
        var execution = new FlywayExecutionResult(exitCode, output, $"near {password}");

        var exception = Assert.Throws<FlywayException>(
            () => FlywayOutputParser.Parse<InfoResult>(execution, password));

        Assert.Equal(exitCode, exception.ExitCode);
        Assert.Null(exception.Error);
        Assert.DoesNotContain(password, exception.Message);
        Assert.DoesNotContain(password, exception.StandardError);
        Assert.Contains("near ********", exception.StandardError);
    }

    [Theory]
    // The password, and how it looks inside a JSON string written by Flyway.
    [InlineData("s3\"cret", "s3\\\"cret")]
    [InlineData("s3\\cret", "s3\\\\cret")]
    [InlineData("a&'<>cret", "a&'<>cret")]
    [InlineData("ção cret", "ção cret")]
    public void PasswordInAnErrorMessageIsMasked(string password, string encoded)
    {
        var execution = new FlywayExecutionResult(
            1, $"{{\"error\": {{\"message\": \"bad url ?password={encoded}\"}}}}", string.Empty);

        var exception = Assert.Throws<FlywayException>(
            () => FlywayOutputParser.Parse<InfoResult>(execution, password));

        Assert.DoesNotContain("cret", exception.Message);
        Assert.DoesNotContain("cret", exception.Error!.Message);
        Assert.DoesNotContain("cret", exception.StandardOutput);
    }

    private const string LogLines =
        "Picked up JAVA_TOOL_OPTIONS: -Xmx1g\r\n" +
        "{\"level\":\"INFO\",\"message\":\"| sel |\"}\r\n" +
        "{not json\r\n" +
        "{\"other\":1}\r\n" +
        "{\"level\":\"WARN\",\"message\":\"DB: s3cret \\\"é\\\"\"}\r\n";

    [Fact]
    public void ResultCarriesTheLogWithoutThePassword()
    {
        var execution = new FlywayExecutionResult(0, """{ "version": "13.15.0", "command": "version" }""", LogLines);

        var log = FlywayOutputParser.Parse<VersionResult>(execution, "s3cret").Log;

        Assert.Equal(["INFO: | sel |", "WARN: DB: ******** \"é\""], log.Select(entry => entry.ToString()));
    }

    [Theory]
    [InlineData("""{ "error": { "message": "boom" } }""")]
    [InlineData("not json")]
    public void FailureCarriesTheLog(string output)
    {
        var execution = new FlywayExecutionResult(1, output, LogLines);

        var exception = Assert.Throws<FlywayException>(() => FlywayOutputParser.Parse<VersionResult>(execution, "s3cret"));

        Assert.Equal(2, exception.Log.Count);
        Assert.DoesNotContain("s3cret", exception.Log[1].Message);
    }

    [Fact]
    public void ReleaseCandidateVersionIsKeptAsText()
    {
        var execution = new FlywayExecutionResult(0, """{ "version": "11.18.0-rc1131", "command": "version" }""", "");

        Assert.Equal("11.18.0-rc1131", FlywayOutputParser.Parse<VersionResult>(execution).FlywayVersion);
    }
}
