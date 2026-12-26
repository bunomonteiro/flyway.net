using System.Text.Encodings.Web;
using System.Text.Json;
using Flyway.net.Execution;

namespace Flyway.net.Results;

/// <summary>Turns what a run with <c>-outputType=json</c> and <c>-outputLogsInJson=true</c> wrote into a result or a <see cref="FlywayException"/>.</summary>
internal static class FlywayOutputParser
{
    private const string Masked = "********";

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

                return root.Deserialize<T>(Options)! with { Log = ReadLog(execution.StandardError, password) };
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
        // What is read from the answer goes into the exception, so the password is masked in its texts.
        using var masked = string.IsNullOrEmpty(password) ? null : Mask(root, password!);
        var answer = masked?.RootElement ?? root;
        var error = (masked is null ? element : answer.GetProperty("error")).Deserialize<FlywayError>(Options)!;

        // Only a command that got to run reports what it did along with the error.
        var partial = IsResultOf<T>(root) ? answer.Deserialize<T>(Options) : null;

        var log = ReadLog(execution.StandardError, password);

        return new FlywayException(
            error.Message ?? $"Flyway failed with exit code {execution.ExitCode}.",
            execution.ExitCode,
            Redact(execution.StandardOutput, password)!,
            Redact(execution.StandardError, password)!,
            error,
            partial is null ? null : partial with { Log = log })
        {
            Log = log,
        };
    }

    private static JsonDocument Mask(JsonElement element, string password)
    {
        using var stream = new MemoryStream();

        using (var writer = new Utf8JsonWriter(stream))
        {
            Copy(element, writer, password);
        }

        return JsonDocument.Parse(stream.ToArray());
    }

    // Read by code, ours or the caller's, and never text of the user: masking them would spoil them.
    private static readonly HashSet<string> Codes =
        new(StringComparer.OrdinalIgnoreCase) { "operation", "errorCode", "subErrorCode", "sqlState", "installedOnUTC" };

    // Only texts are changed, so that a password such as "1" does not spoil the numbers.
    private static void Copy(JsonElement element, Utf8JsonWriter writer, string password)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                writer.WriteStartObject();

                foreach (var property in element.EnumerateObject())
                {
                    writer.WritePropertyName(property.Name);

                    if (Codes.Contains(property.Name))
                    {
                        property.Value.WriteTo(writer);
                    }
                    else
                    {
                        Copy(property.Value, writer, password);
                    }
                }

                writer.WriteEndObject();
                break;

            case JsonValueKind.Array:
                writer.WriteStartArray();

                foreach (var item in element.EnumerateArray())
                {
                    Copy(item, writer, password);
                }

                writer.WriteEndArray();
                break;

            case JsonValueKind.String:
                writer.WriteStringValue(element.GetString()!.Replace(password, Masked));
                break;

            default:
                element.WriteTo(writer);
                break;
        }
    }

    // One JSON object per line. Anything else there, such as a message of Java, stays in StandardError only.
    private static IReadOnlyList<FlywayLogEntry> ReadLog(string standardError, string? password)
    {
        var entries = new List<FlywayLogEntry>();

        foreach (var line in standardError.Split('\n'))
        {
            if (!line.StartsWith("{", StringComparison.Ordinal))
            {
                continue;
            }

            try
            {
                var entry = JsonSerializer.Deserialize<FlywayLogEntry>(line, Options);

                if (entry is { Level.Length: > 0, Message: not null })
                {
                    entries.Add(entry with { Message = Redact(entry.Message, password)! });
                }
            }
            catch (JsonException)
            {
                // Not a line of the log.
            }
        }

        return entries;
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
            innerException: inner)
        {
            Log = ReadLog(execution.StandardError, password),
        };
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

        return text.Replace(password!, Masked).Replace(encoded, Masked);
    }
}
