<p align="center">
  <img src="omniport_logo.svg" alt="Omniport logo" width="180" />
</p>

<h1 align="center">Omniport</h1>

<p align="center">
  A Standardized Provider Abstraction Library (SPAL) for swapping SQL Server,
  PostgreSQL, Cosmos DB, and MongoDB storage backends via configuration only.
</p>

---

## What is Omniport?

Omniport gives every microservice a single shared contract,
`IStorageBrokerProvider`, that each database provider implements. A
microservice keeps its own `StorageBroker` — it still owns its entity model,
`OnModelCreating`, and migrations — but delegates all provider-specific
configuration (which EF Core provider to use, connection strings, dialect
quirks) to whichever `IStorageBrokerProvider` is injected.

The result: swapping a microservice's database backend is a config value
change (`Storage:Backend`) plus a connection string — no recompilation of
business logic.

This follows **The Standard**, Chapter 1.8 — Standardized Provider
Abstraction Libraries (SPAL).

## Packages

| Package | Purpose |
|---|---|
| [`Omniport`](Omniport) | The shared contract (`IStorageBrokerProvider`, `TargetServerType`). Every other package depends on it. Kept small and stable — a breaking change here is a breaking change everywhere. |
| [`Omniport.SqlServer`](Omniport.SqlServer) | SQL Server provider (`Microsoft.EntityFrameworkCore.SqlServer`). |
| [`Omniport.PostgreSql`](Omniport.PostgreSql) | PostgreSQL provider (`Npgsql.EntityFrameworkCore.PostgreSQL`), plus a `DateTimeOffsetTruncationInterceptor` that handles the Postgres `timestamptz` precision mismatch against .NET's `DateTimeOffset`. |
| [`Omniport.Cosmos`](Omniport.Cosmos) | Cosmos DB provider (`Microsoft.EntityFrameworkCore.Cosmos`), with local-emulator support via `CosmosStorageBrokerOptions`. |
| [`Omniport.MongoDb`](Omniport.MongoDb) | MongoDB provider (`MongoDB.EntityFrameworkCore`), with local-instance support via `MongoDbStorageBrokerOptions`. |

Only reference the providers a given microservice actually needs — there's
no requirement to pull in all four if a service will only ever run against
one or two backends.

## Install

Omniport 1.1.0 and later need .NET 11 and EF Core 11. On .NET 10, stay on 1.0.0. The Cosmos and MongoDB
providers are not on NuGet yet.

```bash
dotnet add package Omniport
dotnet add package Omniport.SqlServer     # or PostgreSql / Cosmos / MongoDb
```

Pin exact versions in consuming services — don't float:

```xml
<PackageReference Include="Omniport" Version="1.3.0" />
<PackageReference Include="Omniport.SqlServer" Version="1.3.0" />
```

## Usage

### 1. `StorageBroker` — delegate provider config to Omniport

On SQL Server and PostgreSQL, inherit from `OmniportContext` instead of `EFxceptionsContext`:

```csharp
public partial class StorageBroker : OmniportContext, IStorageBroker
{
    public StorageBroker(IStorageBrokerProvider storageBrokerProvider)
        : base(storageBrokerProvider)
    { }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // this service's own entity configuration goes here first
        this.StorageBrokerProvider.ConfigureModel(modelBuilder);
    }
}
```

`OmniportContext` calls the provider's `Configure` and `ConfigureConventions`. If you override
`OnConfiguring` or `ConfigureConventions`, call the base method.

It also throws the same EFxceptions (`DuplicateKeyException`,
`DuplicateKeyWithUniqueIndexException`, `ForeignKeyConstraintConflictException`, ...) on both
databases. `EFxceptionsContext` only understands SQL Server: on PostgreSQL it replaces them
with an `InvalidCastException`. In foundation services, catch `DbException` rather than
`SqlException`, so a failure of either database is handled.

Create the schema once at startup, after `builder.Build()`, not in the `StorageBroker`
constructor, which runs on every request:

```csharp
// Cosmos and MongoDB are schemaless: call EnsureCreatedAsync() there instead.
await storageBroker.Database.MigrateAsync();
```

### 2. `Program.cs` — pick a provider from config

```csharp
string connectionString = builder.Configuration.GetConnectionString("DefaultConnection");

IStorageBrokerProvider storageBrokerProvider = StorageBrokerProviderFactory.Create(
    storageBackend: builder.Configuration["Storage:Backend"],
    storageBrokerProviders: new Dictionary<string, Func<IStorageBrokerProvider>>
    {
        ["SqlServer"] = () => new SqlServerStorageBrokerProvider(
            connectionString,
            migrationsAssembly: "YourService.SqlServer",
            isRetryOnFailureEnabled: true),

        ["PostgreSql"] = () => new PostgreSqlStorageBrokerProvider(
            connectionString,
            migrationsAssembly: "YourService.PostgreSql",
            isRetryOnFailureEnabled: true),

        ["Cosmos"] = () => new CosmosStorageBrokerProvider(new CosmosStorageBrokerOptions
        {
            ConnectionString = connectionString,
            DatabaseName = builder.Configuration["Storage:Cosmos:DatabaseName"],
            TargetServerType = builder.Configuration.GetValue<bool>("Storage:UseLocalEmulator")
                ? TargetServerType.Local
                : TargetServerType.Remote
        }),

        ["MongoDb"] = () => new MongoDbStorageBrokerProvider(new MongoDbStorageBrokerOptions
        {
            ConnectionString = connectionString,
            DatabaseName = builder.Configuration["Storage:MongoDb:DatabaseName"],
            TargetServerType = builder.Configuration.GetValue<bool>("Storage:UseLocalEmulator")
                ? TargetServerType.Local
                : TargetServerType.Remote
        })
    });

builder.Services.AddSingleton(storageBrokerProvider);
builder.Services.AddDbContext<StorageBroker>();
```

List only the backends the service supports. A missing or misspelled
`Storage:Backend` stops the service at startup with an error that names the valid
values.

`isRetryOnFailureEnabled` is off unless you ask for it. EF Core does not allow retry
together with transactions you begin yourself, so leave it off in a service that
opens its own. Once retries run out, the database's own error is thrown.

#### Locks

SQL Server and PostgreSQL write locks differently, so ask the provider for them. Both kinds need a
transaction and last until it ends. Cosmos and MongoDB throw `NotSupportedException`.

```csharp
// One row, locked until the transaction ends, or null when it does not exist.
Account account = await this.StorageBrokerProvider
    .SelectByIdForUpdateAsync<Account>(this, accountId, cancellationToken);

// A name of your own, for work that no single row stands for.
await this.StorageBrokerProvider
    .LockAsync(this, $"vehicle:{vehicleId}", TimeSpan.FromSeconds(15), cancellationToken);
```

A lock that is not given in time throws the database's own `DbException`.

### 3. `appsettings.json`

```json
{
  "Storage": {
    "Backend": "SqlServer",
    "UseLocalEmulator": false,
    "Cosmos": { "DatabaseName": "YourServiceDB" },
    "MongoDb": { "DatabaseName": "YourServiceDB" }
  },
  "ConnectionStrings": {
    "DefaultConnection": "Server=...;Database=...;"
  }
}
```

Switching backends is now: change `Storage:Backend` + `ConnectionStrings:DefaultConnection`.
Nothing else in the microservice changes.

### 4. Migrations (SQL Server / PostgreSQL only)

Cosmos and MongoDB are schemaless — they don't support `dotnet ef migrations`.
Provisioning happens via `Database.EnsureCreated()` at startup instead (see
the `StorageBroker` snippet above).

For SQL Server and PostgreSQL, each relational provider project in the
**consuming microservice's own repo** needs a design-time factory so
`dotnet ef` can construct a `StorageBroker` without full app startup:

```csharp
internal class SqlServerContextFactory : IDesignTimeDbContextFactory<StorageBroker>
{
    public StorageBroker CreateDbContext(string[] args)
    {
        string connectionString =
            Environment.GetEnvironmentVariable("SQLSERVER_CONNECTION_STRING")
                ?? "Server=localhost;Database=YourServiceDB;Trusted_Connection=True;TrustServerCertificate=True";

        return new StorageBroker(
            new SqlServerStorageBrokerProvider(connectionString, "YourService.SqlServer"));
    }
}
```

```bash
dotnet ef migrations add InitialCreate --project YourService.SqlServer --context StorageBroker --output-dir Migrations
dotnet ef database update --project YourService.SqlServer --context StorageBroker
```

Give the same migration the same name across providers (`InitialCreate`,
`AddUsageLimitIndex`, ...) even though they live in separate folders, so it's
obvious they correspond to the same logical schema change. Run
`dotnet ef database update` for every provider on every deploy, not just the
currently-active one, so a future `Storage:Backend` flip doesn't hit a
stale/uninitialized database.

### 5. Provider-specific notes

**PostgreSQL** — the provider translates a model written in SQL Server's terms, so one
`OnModelCreating` serves both databases:

| In the model | On PostgreSQL |
|---|---|
| `DateTimeOffset` | `timestamptz` at microsecond precision. `DateTimeOffsetTruncationInterceptor` truncates outgoing values to match and converts them to UTC, the only offset Npgsql accepts. Entities are truncated as they are saved, so a returned date equals the stored one. |
| `byte[]` with `IsRowVersion()` | The `xmin` system column, which changes on every update. The property stays a `byte[]`. |
| `HasFilter("[IsReplay] = 0")` | `"IsReplay" = FALSE` |
| Unique index with `HasFilter(null)` | `NULLS NOT DISTINCT` (PostgreSQL 15 or later), so empty values count as equal. |
| `IsCaseInsensitive()` (`Omniport.Extensions`) | A `citext` column. SQL Server ignores case by default; PostgreSQL does not, so mark emails, SKUs and codes. |

It does not translate raw SQL or explicit SQL Server column types such as `nvarchar(max)`.
A `DateTime` must be UTC, or mapped to a `date` column. `citext` has no maximum length, so
validate the length in your service.

Upgrading from 1.1.0 or earlier on PostgreSQL: add a migration if your model has a unique
index with `HasFilter(null)`. From 1.0.0, also if it has row versions or filtered indexes.

**Cosmos DB** — entities need a partition key configured per-entity in the
**microservice's** `OnModelCreating`, since only the microservice knows its
entity shapes: `modelBuilder.Entity<T>().HasPartitionKey(x => x.SomeProperty)`.

**MongoDB** — `MongoDB.EntityFrameworkCore` is newer and less
feature-complete than the relational/Cosmos EF Core providers (no migrations,
limited LINQ operator support, different owned-entity mapping). Confirm
current capabilities against the
[official docs](https://www.mongodb.com/docs/entity-framework/current/)
before relying on advanced query patterns. If it's too limited for a given
service, that service can bypass `DbContext` and use `MongoDB.Driver`
directly for the affected operations while still using
`MongoDbStorageBrokerProvider` elsewhere — that's a microservice-level
decision and doesn't change this library.

Additional MongoDB specifics to configure in the **microservice's**
`OnModelCreating`:

```csharp
// MongoDB has no native DateTimeOffset — store as UTC DateTime and convert.
modelBuilder.Entity<YourEntity>()
    .Property(e => e.CreatedAt)
    .HasConversion(v => v.UtcDateTime, v => new DateTimeOffset(v, TimeSpan.Zero));

// MongoDB documents use `_id` as the primary key field by convention.
modelBuilder.Entity<YourEntity>()
    .Property(e => e.Id)
    .HasElementName("_id");
```

### 6. External Mockability (Cloud-Foreign compliance)

For Acceptance Testing / Airplane-Mode runs, each provider supports a local
target via `TargetServerType.Local`:

- **SQL Server / PostgreSQL** — point the connection string at a
  [Testcontainers](https://testcontainers.com/)-managed container.
- **Cosmos DB** — run the
  [Azure Cosmos DB Emulator](https://learn.microsoft.com/azure/cosmos-db/local-emulator)
  and set `TargetServerType.Local`, which routes to
  `CosmosStorageBrokerOptions.LocalEmulatorEndpoint` / `LocalEmulatorKey`.
- **MongoDB** — run the official `mongo` Docker image and set
  `TargetServerType.Local`, which routes to
  `MongoDbStorageBrokerOptions.LocalConnectionString`
  (`mongodb://localhost:27017` by default).

`Omniport.Tests.Acceptance` runs the same tests on SQL Server and PostgreSQL containers, so it
needs Docker.

A consuming service's acceptance test suite can drive provider selection
from environment variables (a `PROVIDER` / `CONNECTION_STRING` pair read into
a `ClientBroker`) so a CI matrix runs the whole suite once per backend
without any code duplication — see the pattern description in this repo's
build spec for the full example.

## Versioning

Semver, strictly enforced:

- **PATCH** (`1.0.x`) — bug fixes only, no interface changes.
- **MINOR** (`1.x.0`) — new capability, fully backward compatible (e.g. an
  optional overload).
- **MAJOR** (`x.0.0`) — any change to `IStorageBrokerProvider`'s signature,
  or any change to a provider constructor's parameters. Every consuming
  microservice must bump to this deliberately after testing — never
  auto-float major versions.

### Releasing

1. In a pull request titled `RELEASES: ...`, raise `<Version>` in `Omniport`, `Omniport.SqlServer` and
   `Omniport.PostgreSql`, and set `<PackageReleaseNotes>` in `Omniport/Omniport.csproj`.
2. Merge it. `build.yml` tests it, tags the version, creates the GitHub release and publishes to NuGet.

Publishing uses [trusted publishing](https://learn.microsoft.com/nuget/nuget-org/trusted-publishing), so
there is no API key. It needs a policy on nuget.org for this repository and `build.yml`, and a
`NUGET_USER` repository secret holding the nuget.org user name.

The workflows are generated. Change `Omniport.Infrastructure.Build` and run it from its output folder; do
not edit the `.yml` files.

## Contributing

This repo follows [The Standard](https://github.com/hassanhabib/The-Standard).
See `.agents/skills/the-standard-*` for the coding, testing, and
contribution-practice rules enforced here.
