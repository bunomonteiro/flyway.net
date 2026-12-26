namespace Flyway.net.IntegrationTests.Infrastructure;

/// <summary>A temporary folder of one test, deleted with it.</summary>
public sealed class TestFolder(string prefix) : IDisposable
{
    private readonly DirectoryInfo _directory = Directory.CreateDirectory(
        Path.Combine(Path.GetTempPath(), $"{prefix}{Guid.NewGuid():N}"));

    public string FullName => _directory.FullName;

    public string Name => _directory.Name;

    public void AddFile(string name, string content) => File.WriteAllText(Path.Combine(FullName, name), content);

    /// <summary>The folder as Flyway sees it: in Docker, where it is mounted.</summary>
    public string PathSeenBy(bool docker) => docker ? "/flyway/sql" : FullName;

    /// <summary>Settings to run the migrations of the folder on a database.</summary>
    public FlywaySettings Settings(bool docker, TestDatabase database) => new()
    {
        Url = docker ? database.NetworkJdbcUrl : database.JdbcUrl,
        User = database.User,
        Password = database.Password,
        Locations = [$"filesystem:{PathSeenBy(docker)}"],
    };

    public void Dispose() => _directory.Delete(recursive: true);
}
