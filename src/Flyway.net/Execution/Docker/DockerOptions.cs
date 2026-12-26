namespace Flyway.net.Execution.Docker;

/// <summary>
/// How to run the Flyway image. Host paths are only mounted: <c>-url</c>, <c>-locations</c> and the like are
/// read inside the container, where <c>localhost</c> is the container itself.
/// </summary>
public sealed class DockerOptions
{
    /// <summary>Image of the Flyway version this library is tested with.</summary>
    public const string DefaultImage = "redgate/flyway:13.15.0-alpine";

    /// <summary>Image to run.</summary>
    public string Image { get; init; } = DefaultImage;

    /// <summary>The <c>docker</c> command, when it is not on the PATH.</summary>
    public string DockerCommand { get; init; } = "docker";

    /// <summary>
    /// Variables of the container, which inherits none from this machine: those that a configuration file reads
    /// with <c>${env.NAME}</c>, or <c>FLYWAY_*</c> ones. The <c>docker</c> command receives them too, to pass
    /// them on by name, so avoid the names it reads itself, such as <c>PATH</c> or <c>DOCKER_HOST</c>.
    /// </summary>
    public IReadOnlyDictionary<string, string?> EnvironmentVariables { get; init; } = new Dictionary<string, string?>();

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

    /// <summary>Other mounts.</summary>
    public IReadOnlyList<DockerVolume> Volumes { get; init; } = new List<DockerVolume>();
}

/// <summary>A file or directory of the host mounted in the container.</summary>
/// <param name="Source">Existing file or directory on the host.</param>
/// <param name="Target">Absolute path inside the container.</param>
/// <param name="ReadOnly">Whether the container may only read it.</param>
public sealed record DockerVolume(string Source, string Target, bool ReadOnly = true);
