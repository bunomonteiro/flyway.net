using System.Text.Encodings.Web;
using System.Text.Json;
using Flyway.net.Execution;

namespace Flyway.net.Results;

/// <summary>Turns what a run with <c>-outputType=json</c> wrote into a result or a <see cref="FlywayException"/>.</summary>
internal static class FlywayOutputParser
{
    private const string Mask = "********";

    private static readonly JsonSerializerOptions Options = new() { PropertyNameCaseInsensitive = true };

    // Escapes like Flyway does: a quote as \" and most other characters as they are.
    private static readonly JsonSerializerOptions AsFlywayEscapes = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <param name="execution">What the run produced.</param>
    /// <param name="password">Masked in everything an exception carries.</param>
    public static T Parse<T>(FlywayExecutionResult execution, string? password = null)
        where T : FlywayResult
    {
        JsonDocument document;

        try
        {
            document = JsonDocument.Parse(execution.StandardOutput);
        }
        catch (JsonException exception)
        {
            throw Unexpected(execution, password, "did not return JSON", exception);
        }

        using (document)
        {
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
            {
                throw Unexpected(execution, password, "did not return a JSON object");
            }

            try
            {
                if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
                {
                    throw Failure<T>(execution, password, root, error);
                }

                if (execution.ExitCode != 0 || !IsResultOf<T>(root))
                {
                    throw Unexpected(execution, password, $"did not return a {typeof(T).Name}");
                }

                return root.Deserialize<T>(Options)!;
            }
            catch (Exception exception) when (exception is JsonException or FormatException or InvalidOperationException)
            {
                throw Unexpected(execution, password, $"returned a {typeof(T).Name} that could not be read", exception);
            }
        }
    }

    private static FlywayException Failure<T>(
        FlywayExecutionResult execution, string? password, JsonElement root, JsonElement element)
        where T : FlywayResult
    {
        var error = element.Deserialize<FlywayError>(Options)!;
        error = error with { Message = Redact(error.Message, password) };

        // Only a command that got to run reports what it did along with the error.
        var partial = IsResultOf<T>(root) ? root.Deserialize<T>(Options) : null;

        return new FlywayException(
            error.Message ?? $"Flyway failed with exit code {execution.ExitCode}.",
            execution.ExitCode,
            Redact(execution.StandardOutput, password)!,
            Redact(execution.StandardError, password)!,
            error,
            partial);
    }

    // How each document says which command wrote it.
    private static bool IsResultOf<T>(JsonElement root)
    {
        if (typeof(T) == typeof(TestConnectionResult))
        {
            return root.TryGetProperty("successfulConnections", out _);
        }

        var (property, name) =
            typeof(T) == typeof(VersionResult) ? ("command", "version")
            : typeof(T) == typeof(ListEnginesResult) ? ("command", "list-engines")
            : ("operation", typeof(T).Name.Replace("Result", string.Empty));

        return root.TryGetProperty(property, out var value)
            && string.Equals(value.GetString(), name, StringComparison.OrdinalIgnoreCase);
    }

    private static FlywayException Unexpected(
        FlywayExecutionResult execution, string? password, string what, Exception? inner = null)
    {
        var output = Redact(execution.StandardOutput, password)!;
        var error = Redact(execution.StandardError, password)!;

        return new FlywayException(
            $"Flyway {what} (exit code {execution.ExitCode}).{Environment.NewLine}" +
            $"stdout: {output.Trim()}{Environment.NewLine}stderr: {error.Trim()}",
            execution.ExitCode,
            output,
            error,
            innerException: inner);
    }

    private static string? Redact(string? text, string? password)
    {
        if (text is null || string.IsNullOrEmpty(password))
        {
            return text;
        }

        // As typed and as it appears inside a JSON string.
        var quoted = JsonSerializer.Serialize(password, AsFlywayEscapes);
        var encoded = quoted.Substring(1, quoted.Length - 2);

        return text.Replace(password!, Mask).Replace(encoded, Mask);
    }
}
