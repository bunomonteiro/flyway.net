namespace Flyway.net.Execution.Docker;

/// <summary>
/// How to run the Flyway image. Host paths are only mounted: <c>-url</c>, <c>-locations</c> and the like are
/// read inside the container, where <c>localhost</c> is the container itself.
/// </summary>
public sealed class DockerOptions
{
    public const string DefaultImage = "redgate/flyway:13.15.0-alpine";

    public string Image { get; init; } = DefaultImage;

    /// <summary>The <c>docker</c> command, when it is not on the PATH.</summary>
    public string DockerCommand { get; init; } = "docker";

    /// <summary>Network of the container, so that the database can be reached by its name.</summary>
    public string? Network { get; init; }

    /// <summary>Entries such as <c>host.docker.internal:host-gateway</c>.</summary>
    public IReadOnlyList<string> ExtraHosts { get; init; } = new List<string>();

    /// <summary>User of the container, such as <c>1000:1000</c>. The image runs as root by default.</summary>
    public string? User { get; init; }

    /// <summary>Mounted read-only on <c>/flyway/sql</c>, the default location of the image.</summary>
    public string? SqlDirectory { get; init; }

    /// <summary>Mounted read-only on <c>/flyway/conf</c>.</summary>
    public string? ConfDirectory { get; init; }

    /// <summary>Mounted read-only on <c>/flyway/drivers</c>.</summary>
    public string? DriversDirectory { get; init; }

    /// <summary>Mounted read-only on <c>/flyway/jars</c>.</summary>
    public string? JarsDirectory { get; init; }

    /// <summary>Mounted on <c>/flyway/project</c>, which becomes the working directory of Flyway.</summary>
    public string? ProjectDirectory { get; init; }

    public IReadOnlyList<DockerVolume> Volumes { get; init; } = new List<DockerVolume>();
}

/// <param name="Source">Existing file or directory on the host.</param>
/// <param name="Target">Absolute path inside the container.</param>
public sealed record DockerVolume(string Source, string Target, bool ReadOnly = true);
