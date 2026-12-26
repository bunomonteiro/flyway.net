# flyway.net
A [Flyway] wrapper for .NET: run the Flyway command line from your application, with typed settings and results.

- Flyway **13.15.0**, open source edition, installed on the machine or through the
  [redgate/flyway](https://hub.docker.com/r/redgate/flyway) image.
- .NET Standard 2.0 (including .NET Framework) and .NET 10.
- Tested on Windows and Linux against PostgreSQL. macOS and other databases are not verified.

### Maintained by
[Bruno Monteiro][b'uno], also known as [b'uno].

## Install
```
dotnet add package Flyway.net
```

You also need Flyway: either [download the command line][flyway downloads] and extract it, or have Docker.
The library does not download it.

Coming from 1.x? The API changed: see [Migrating from 1.x](#migrating-from-1x).

## How to use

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
The container also inherits no environment variables. Give it those Flyway needs:

```c#
var options = new DockerOptions
{
    SqlDirectory = @"[migrations path]",
    EnvironmentVariables = new Dictionary<string, string?> { ["DB_PASSWORD"] = password },
};
```

A local run inherits those of your process, and `LocalFlywayExecutor.EnvironmentVariables` adds to them.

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
What is left null in `FlywaySettings` is not sent, so Flyway's configuration files apply.

Not every parameter of Flyway has a property. The others, including those of a database, go in
`AdditionalParameters`, by the name Flyway gives them:

```c#
var settings = new FlywaySettings
{
    AdditionalParameters = new Dictionary<string, string>
    {
        ["tablespace"] = "fast",
        ["postgresql.transactional.lock"] = "false",
    },
};
```

See the [Flyway reference] for the names. Flyway rejects one it does not know.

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
- A password written as is stays in plain text in the file. With Docker, `${env.NAME}` needs the variable in
  `DockerOptions.EnvironmentVariables`.
- Relative paths are resolved against Flyway's working directory, not the file's folder. With Docker, paths are
  those of the container, such as `/flyway/sql`.
- Flyway also reads the `conf/flyway.toml` of its installation, if there is one.
- Flyway ignores an unknown key of an environment, with no more than a warning in the `Log`.

### Log
Every result has a `Log` with what Flyway reported while running, including what migrations and callbacks
wrote, such as the tables of a `select` and the notices of the database. A `FlywayException` has it too.

```c#
var migrate = await flyway.MigrateAsync(settings);

foreach (var entry in migrate.Log)
{
    Console.WriteLine(entry); // INFO: Migrating schema "public" to version "1 - create person"
}
```

The log arrives when the command ends, not while it runs. It can hold data that your scripts `select`, so
mind where you write it. To run without the SQL callbacks, set `SkipDefaultCallbacks`.

Set `Debug = true` to have Flyway's debug messages in the log too, as entries of level `DEBUG`.

### Errors
A command that fails throws `FlywayException`, with `ErrorCode`, `SqlState`, `ExitCode` and, for a failed
migration, `PartialResult`.

```c#
try
{
    await flyway.MigrateAsync(settings);
}
catch (FlywayException exception)
{
    var applied = exception.PartialResult as MigrateResult;
    logger.LogError("{Code}: {Message}", exception.ErrorCode, exception.Message);
}
```

A failed validation is not an error: `ValidateAsync` returns `ValidationSuccessful: false`.

## Inside a container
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

## Migrating from 1.x
2.0 is a new API: nothing of 1.x is kept.

### What you need
| | 1.x | 2.0 |
|---|---|---|
| Flyway | 6.4.0 | 13.15.0 |
| Runs through | `cmd /c flyway`, Windows only | Java directly, or Docker; Windows and Linux |
| Targets | .NET Standard 2.0 | .NET Standard 2.0 and .NET 10 |

Your migrations may need attention too: read the Flyway release notes from 7 to 13.

### Code
```c#
// 1.x
var flyway = new Flyway(@"C:\flyway");
var options = new FlywayMigrateOptionGroup();
options.Url.Value = url;
options.User.Value = user;
options.Password.Value = password;

var result = flyway.Migrate(options);
if (result.HasError) Console.WriteLine(result.ErrorMessage);

// 2.0
var flyway = new FlywayClient(new LocalFlywayExecutor(new FlywayInstallation(@"C:\flyway")));
var settings = new FlywaySettings { Url = url, User = user, Password = password };

try
{
    var result = await flyway.MigrateAsync(settings);
}
catch (FlywayException exception)
{
    Console.WriteLine(exception.Message);
}
```

### Types and members
| 1.x | 2.0 |
|---|---|
| `Flyway` | `FlywayClient`, with an executor |
| `Migrate`, `Info`, ... and their `Async` versions | Only `MigrateAsync`, `InfoAsync`, ... |
| `Flyway*OptionGroup` and `Flyway*Option` | `FlywaySettings`, one record for every command |
| `options.Url.Value = x` | `new FlywaySettings { Url = x }`, then `settings with { ... }` |
| `FlywayOutputResult` | One result per command: `MigrateResult`, `InfoResult`, ... |
| `HasError`, `ErrorMessage` | `FlywayException` |
| `RawOutput` | `Log` of the result or of the `FlywayException` |
| `History` | `InfoResult.Migrations`, `MigrateResult.Migrations` |
| `Version` (`SemVer`), `Edition` | `FlywayResult.FlywayVersion`, `VersionResult.Edition` |
| `FlywayConfiguration` (`.conf` file) | `FlywayConfiguration` (`flyway.toml`), a different class |
| `FlywayPath` | `FlywayInstallation` |
| `WorkingDirectory` | `LocalFlywayExecutor.WorkingDirectory` |

### Parameters that changed
| 1.x | 2.0 |
|---|---|
| `IgnoreMissingMigrations`, `IgnoreIgnoredMigrations`, `IgnorePendingMigrations`, `IgnoreFutureMigrations` | `IgnoreMigrationPatterns`, such as `["*:missing", "*:future"]` |
| `CleanOnValidationError` | Removed by Flyway: call `ValidateAsync`, then `CleanAsync` |
| `BaselineVersion` as a number | A string, such as `"1.2"` |
| `Resolvers`, `JarDirs`, `SqlMigrationSuffixes` as strings | Lists |
| `TableSpace` | `AdditionalParameters`, as `tablespace` |
| `Color`, `OutputQueryResults` | Not needed: results are objects |
| `Undo`, `DryRunOutput`, `ErrorOverrides`, `Stream`, `Batch`, `OracleSqlplus`, `UndoSqlMigrationPrefix`, `LicenseKey` | Paid editions, not supported by this library |

Since Flyway 9, `clean` is **disabled by default**: set `CleanDisabled = false` to use it.

### Configuration files
Move `flyway.conf` to `flyway.toml`. An old file can still be passed in `FlywaySettings.ConfigFiles` while you
do, but then leave `Environment` and `JdbcProperties` unset, or Flyway rejects the command.

## Changelog

v. 2.0.0
- Flyway 13.15.0, with a new API
- Local and Docker execution, on Windows and Linux
- Typed results and errors, and `flyway.toml` support
- .NET 10 and .NET Standard 2.0

v. 1.1.1 (09/2020)
- Fix: Flyway constructor accepts FlywayConfiguration

v. 1.1.0 (04/2020)
- Updated to version 6.4.0 of Flyway

v. 1.0.0 (04/2020)
- First Release

## Developing
Tests need the .NET 10 SDK, Docker, and the Flyway command line in `flyway-13.15.0/` or in the folder named by
the `FLYWAY_HOME` variable.

```
dotnet test --solution Flyway.net.sln
```

## License

The **flyway.net** source code is issued under [MIT license][MIT], a permissive free license, which means you can modify it as you please, and incorporate it into your own commercial or non-commercial software.

**Free Software, oh yeah!**

   [flyway]: <https://github.com/flyway/flyway>
   [Flyway reference]: <https://documentation.red-gate.com/fd/reference-277578363.html>
   [flyway downloads]: <https://github.com/flyway/flyway/releases/tag/flyway-13.15.0>
   [b'uno]: <http://brunomonteiro.dev>
   [MIT]: <http://opensource.org/licenses/MIT>
