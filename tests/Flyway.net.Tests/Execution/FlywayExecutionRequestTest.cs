using Flyway.net.Execution;

namespace Flyway.net.Tests.Execution;

public class FlywayExecutionRequestTest
{
    [Theory]
    [InlineData("-password=secret")]
    [InlineData("-PASSWORD=secret")]
    [InlineData("-environments.local.password=secret")]
    public void PasswordAsArgumentIsRejected(string argument)
    {
        var exception = Assert.Throws<ArgumentException>(() => new FlywayExecutionRequest(new[] { argument }));

        Assert.DoesNotContain("secret", exception.Message);
    }

    [Fact]
    public void PlaceholderCalledPasswordIsAllowed()
    {
        var request = new FlywayExecutionRequest(new[] { "-placeholders.password=x" });

        Assert.Equal(new[] { "-placeholders.password=x" }, request.Arguments);
    }
}
