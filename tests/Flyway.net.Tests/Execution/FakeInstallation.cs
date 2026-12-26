namespace Flyway.net.Tests.Execution;

/// <summary>A folder that looks enough like a Flyway installation.</summary>
internal sealed class FakeInstallation : IDisposable
{
    public FakeInstallation()
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"flyway net {Guid.NewGuid():N}");
        Directory.CreateDirectory(System.IO.Path.Combine(Path, "lib", "flyway"));
    }

    public string Path { get; }

    public string AddBundledJava()
    {
        var bin = Directory.CreateDirectory(System.IO.Path.Combine(Path, "jre", "bin")).FullName;
        var java = System.IO.Path.Combine(bin, System.IO.Path.DirectorySeparatorChar == '\\' ? "java.exe" : "java");
        File.WriteAllText(java, string.Empty);
        return java;
    }

    public void Dispose() => Directory.Delete(Path, recursive: true);
}
