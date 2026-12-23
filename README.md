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
| [`Omniport.PostgreSql`](Omniport.PostgreSql) | PostgreSQL provider (`Npgsql.EntityFrameworkCore.PostgreSQL`), plus what makes a service written for SQL Server behave the same on PostgreSQL. See [Provider-specific notes](#5-provider-specific-notes). |
| [`Omniport.Cosmos`](Omniport.Cosmos) | Cosmos DB provider (`Microsoft.EntityFrameworkCore.Cosmos`), with local-emulator support via `CosmosStorageBrokerOptions`. |
| [`Omniport.MongoDb`](Omniport.MongoDb) | MongoDB provider (`MongoDB.EntityFrameworkCore`), with local-instance support via `MongoDbStorageBrokerOptions`. |

Only reference the providers a given microservice actually needs — there's
no requirement to pull in all four if a service will only ever run against
one or two backends.

## Install

```bash
dotnet add package Omniport
dotnet add package Omniport.SqlServer     # or PostgreSql / Cosmos / MongoDb
```

Pin exact versions in consuming services — don't float:

```xml
<PackageReference Include="Omniport" Version="2.0.0" />
<PackageReference Include="Omniport.SqlServer" Version="2.0.0" />
```

## Usage

### 1. `StorageBroker` — delegate provider config to Omniport

```csharp
public partial class StorageBroker : EFxceptionsContext, IStorageBroker
{
    private readonly IStorageBrokerProvider storageBrokerProvider;

    public StorageBroker(IStorageBrokerProvider storageBrokerProvider)
    {
        this.storageBrokerProvider = storageBrokerProvider;
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        this.storageBrokerProvider.Configure(optionsBuilder);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // this service's own entity configuration goes here first: ConfigureModel
        // adapts what it finds
        this.storageBrokerProvider.ConfigureModel(modelBuilder);
    }

    protected override void ConfigureConventions(
        ModelConfigurationBuilder configurationBuilder) =>
            this.storageBrokerProvider.ConfigureConventions(configurationBuilder);
}
```

### 2. `Program.cs` — pick a provider from config

```csharp
string backend = builder.Configuration["Storage:Backend"]; // "SqlServer" | "PostgreSql" | "Cosmos" | "MongoDb"
string connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
string migrationsAssembly = $"YourService.{backend}";

builder.Services.AddSingleton<IStorageBrokerProvider>(_ => backend switch
{
    "SqlServer" => new SqlServerStorageBrokerProvider(connectionString, migrationsAssembly),
    "PostgreSql" => new PostgreSqlStorageBrokerProvider(connectionString, migrationsAssembly),
    "Cosmos"    => new CosmosStorageBrokerProvider(new CosmosStorageBrokerOptions
    {
        ConnectionString = connectionString,
        DatabaseName = builder.Configuration["Storage:Cosmos:DatabaseName"],
        TargetServerType = builder.Configuration.GetValue<bool>("Storage:UseLocalEmulator")
            ? TargetServerType.Local
            : TargetServerType.Remote
    }),
    "MongoDb"   => new MongoDbStorageBrokerProvider(new MongoDbStorageBrokerOptions
    {
        ConnectionString = connectionString,
        DatabaseName = builder.Configuration["Storage:MongoDb:DatabaseName"],
        TargetServerType = builder.Configuration.GetValue<bool>("Storage:UseLocalEmulator")
            ? TargetServerType.Local
            : TargetServerType.Remote
    }),
    _ => throw new NotSupportedException($"Unsupported storage backend: {backend}")
});

builder.Services.AddDbContext<StorageBroker>();

// after builder.Build(): once at startup, not in the StorageBroker's constructor, which
// runs on every request. Cosmos and MongoDB have no migrations: use EnsureCreatedAsync.
await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<StorageBroker>().Database.MigrateAsync();
}
```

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

A migrations project references its service, so the service can't reference it back. Copy the built
migrations assembly beside the service, on build and on publish. The provider then loads it by the
name you gave as `migrationsAssembly`.

Give the same migration the same name across providers (`InitialCreate`,
`AddUsageLimitIndex`, ...) even though they live in separate folders, so it's
obvious they correspond to the same logical schema change. Run
`dotnet ef database update` for every provider on every deploy, not just the
currently-active one, so a future `Storage:Backend` flip doesn't hit a
stale/uninitialized database.

### 5. Provider-specific notes

**SQL Server and PostgreSQL** — `enableRetryOnFailure: true` on either constructor turns on
Entity Framework's automatic retry. It is off by default, because it can't be combined with
transactions the service opens itself.

Two kinds of lock work the same on both. They need an open transaction and last until it ends:

```csharp
// One row, by its key. Null when there is no such row.
Driver? driver = await this.storageBrokerProvider
    .SelectByIdForUpdateAsync<Driver>(this, driverId, cancellationToken);

// A name, for when there is no row to lock.
await this.storageBrokerProvider
    .LockAsync(this, $"vehicle:{vehicleId}", TimeSpan.FromSeconds(15), cancellationToken);
```

**PostgreSQL** — version 18 or later. The provider covers these differences from SQL Server:

| Difference | What the provider does |
|---|---|
| EFxceptions only reads SQL Server errors | Throws EFxceptions' own exceptions for duplicate keys, unique indexes, foreign keys and missing tables or columns. Any other failed save is a `PostgreSqlUpdateException`, a `DbUpdateException` with the database's error in `StorageException`. |
| No `rowversion` | A `byte[]` property with `IsRowVersion()` gets a new value on every `SaveChanges`. `ExecuteUpdate` and raw SQL don't change it. |
| `timestamptz` holds UTC, to the microsecond | Converts `DateTimeOffset` parameters to UTC and drops the seventh decimal. |
| Text comparison is case-sensitive | Gives text columns a case-insensitive collation. A column with its own collation keeps it. |
| Filtered indexes written as `[Column] = 0` | Rewrites them as `"Column" = 0`, or `= false` for a boolean. |
| Empty values in a unique index are all different | With `HasFilter(null)`, treats them as the same, as SQL Server does. |

Raw SQL is the service's own to write for each database. Catch `DbException`, the base of both
`SqlException` and `NpgsqlException`, where a service catches database errors.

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

A consuming service's acceptance test suite can drive provider selection
from environment variables (a `PROVIDER` / `CONNECTION_STRING` pair read into
a `ClientBroker`) so a CI matrix runs the whole suite once per backend
without any code duplication — see the pattern description in this repo's
build spec for the full example.

### 7. This repository's own tests

`Omniport.Tests.Acceptance` runs every test on a real SQL Server and a real PostgreSQL, in
containers it starts itself. It needs Docker.

## Upgrading from 1.0

- 2.0 needs .NET 11 and Entity Framework Core 11.
- `IStorageBrokerProvider` has two new members, `SelectByIdForUpdateAsync` and `LockAsync`. Only
  a provider of your own has to add them.
- On PostgreSQL, add a migration after the upgrade: text columns change collation. It can fail on a
  unique index if the table already holds two values that differ only in letter case.

## Versioning

Semver, strictly enforced:

- **PATCH** (`1.0.x`) — bug fixes only, no interface changes.
- **MINOR** (`1.x.0`) — new capability, fully backward compatible (e.g. an
  optional overload).
- **MAJOR** (`x.0.0`) — any change to `IStorageBrokerProvider`'s signature,
  or any change to a provider constructor's parameters. Every consuming
  microservice must bump to this deliberately after testing — never
  auto-float major versions.

## Contributing

This repo follows [The Standard](https://github.com/hassanhabib/The-Standard).
See `.agents/skills/the-standard-*` for the coding, testing, and
contribution-practice rules enforced here.
