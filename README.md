# flyway.net
A [Flyway] wrapper for .NET

### Maintained by
[Bruno Monteiro][b'uno], also known as [b'uno].

## How to use (2.0, in development)
Works with Flyway 13.15.0, either installed on the machine or through the
[redgate/flyway](https://hub.docker.com/r/redgate/flyway) image. Targets .NET Standard 2.0 and .NET 10.

The 1.x API no longer exists, and the 2.0 package is not published yet.

### Create a client
```c#
// A Flyway command line extracted on this machine
var flyway = new FlywayClient(new LocalFlywayExecutor(new FlywayInstallation(@"[flyway path]")));

// or the Docker image
var dockerFlyway = new FlywayClient(new DockerFlywayExecutor(new DockerOptions
{
    Network = "my-network",
    SqlDirectory = @"[migrations path]", // mounted on /flyway/sql
}));
```

With Docker, `Url` and `Locations` are read inside the container: `localhost` is the container itself.

### Run
```c#
var settings = new FlywaySettings
{
    Url = "jdbc:postgresql://localhost:5432/my_database",
    User = "me",
    Password = password,
    Locations = ["filesystem:sql"],
};

var info = await flyway.InfoAsync(settings);
var migrate = await flyway.MigrateAsync(settings);
var validate = await flyway.ValidateAsync(settings); // check validate.ValidationSuccessful

// Change what differs for one command
await flyway.CleanAsync(settings with { CleanDisabled = false });
```

Also available: `RepairAsync`, `BaselineAsync`, `TestConnectionAsync`, `VersionAsync` and `ListEnginesAsync`.
What is left null in `FlywaySettings` is not sent, so Flyway's configuration files apply. Parameters without
a property go in `AdditionalParameters`.

### Configuration file
`FlywayConfiguration` reads and writes `flyway.toml`. How to connect goes in an environment, the rest in
`Settings`, which is the `[flyway]` section.

```c#
var configuration = new FlywayConfiguration // or FlywayConfiguration.Load("flyway.toml")
{
    Settings = new FlywaySettings { Environment = "production", Locations = ["filesystem:sql"] },
};
configuration.Environments["production"] = new FlywayEnvironment
{
    Url = "jdbc:postgresql://localhost:5432/my_database",
    User = "me",
    Password = "${env.DB_PASSWORD}", // Flyway reads the variable; the password stays out of the file
};
configuration.Save("flyway.toml");

await flyway.MigrateAsync(new FlywaySettings { ConfigFiles = ["flyway.toml"] });
```

- What the settings of a command set takes precedence over the file, including `Environment`.
- Saving keeps the keys and sections the library does not know, but **not comments or formatting**.
- A password written as is stays in plain text in the file.
- Relative paths are resolved against Flyway's working directory, not the file's folder. With Docker, paths are
  those of the container, such as `/flyway/sql`.
- Flyway also reads the `conf/flyway.toml` of its installation, if there is one.
- Flyway ignores an unknown key of an environment without any warning.

### Errors
A command that fails throws `FlywayException`, with `ErrorCode`, `SqlState`, `ExitCode` and, for a failed
migration, `PartialResult`.

## Inside a container (2.0, in development)
When your .NET application already runs in a container, it does not need Docker to run Flyway: copy
Flyway **and Java** from the official image and use the local executor. The image has no `jre` folder
inside `/flyway`, so `JAVA_HOME` tells where Java is.

```dockerfile
FROM mcr.microsoft.com/dotnet/runtime:10.0-alpine
COPY --from=redgate/flyway:13.15.0-alpine /flyway /opt/flyway
COPY --from=redgate/flyway:13.15.0-alpine /opt/java/openjdk /opt/java/openjdk
ENV JAVA_HOME=/opt/java/openjdk
COPY app /app
ENTRYPOINT ["dotnet", "/app/app.dll"]
```

```c#
var executor = new LocalFlywayExecutor(new FlywayInstallation("/opt/flyway"));
```

Use an Alpine application image with the Alpine Flyway image: the Java it holds is built for Alpine.

## Todo

v. x
- ☐ Create the new options/parameters present in the new version of [Flyway].

v. 1.1.1 (09/2020)
- ☑ Fix: Flyway constructor accepts FlywayConfiguration

v. 1.1.0 (04/2020)
- ☑ Updated to version 6.4.0 of Flyway

v. 1.0.0 (04/2020)
- ☑ First Release

License
----

The **flyway.net** source code is issued under [MIT license][MIT], a permissive free license, which means you can modify it as you please, and incorporate it into your own commercial or non-commercial software.

**Free Software, oh yeah!**

   [flyway]: <https://github.com/flyway/flyway>
   [flyway commandline]: <https://flywaydb.org/documentation/commandline/#download-and-installation>
   [b'uno]: <http://brunomonteiro.dev>
   [MIT]: <http://opensource.org/licenses/MIT>
