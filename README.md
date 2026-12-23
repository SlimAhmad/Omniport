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
| [`Omniport`](Omniport) | The shared contract (`IStorageBrokerProvider`, `TargetServerType`), `OmniportContext` and `StorageBrokerProviderFactory`. Every other package depends on it. Kept small and stable — a breaking change here is a breaking change everywhere. |
| [`Omniport.SqlServer`](Omniport.SqlServer) | SQL Server provider (`Microsoft.EntityFrameworkCore.SqlServer`). |
| [`Omniport.PostgreSql`](Omniport.PostgreSql) | PostgreSQL provider (`Npgsql.EntityFrameworkCore.PostgreSQL`), plus what makes a model written for SQL Server behave the same on PostgreSQL (see [Provider-specific notes](#5-provider-specific-notes)). |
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
<PackageReference Include="Omniport" Version="1.1.0" />
<PackageReference Include="Omniport.SqlServer" Version="1.1.0" />
```

## Usage

### 1. `StorageBroker` — delegate provider config to Omniport

```csharp
public partial class StorageBroker : OmniportContext, IStorageBroker
{
    private readonly IStorageBrokerProvider storageBrokerProvider;

    public StorageBroker(IStorageBrokerProvider storageBrokerProvider)
        : base(storageBrokerProvider) =>
            this.storageBrokerProvider = storageBrokerProvider;

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
        this.storageBrokerProvider.Configure(optionsBuilder);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // this service's own entity configuration goes here first
        this.storageBrokerProvider.ConfigureModel(modelBuilder);
    }

    protected override void ConfigureConventions(
        ModelConfigurationBuilder configurationBuilder) =>
            this.storageBrokerProvider.ConfigureConventions(configurationBuilder);
}
```

`OmniportContext` takes the place of `EFxceptionsContext`, which understands SQL
Server errors only. It throws the same EFxceptions types (`DuplicateKeyException`,
`DuplicateKeyWithUniqueIndexException`, `ForeignKeyConstraintConflictException`,
...) on both SQL Server and PostgreSQL. For errors that have no such type, catch
`System.Data.Common.DbException` in your services rather than `SqlException`: it is
the parent of both providers' errors.

Apply migrations once at startup, not in the broker's constructor. For Cosmos and
MongoDB, which have no migrations, call `Database.EnsureCreatedAsync()` there instead:

```csharp
var app = builder.Build();

await using (AsyncServiceScope scope = app.Services.CreateAsyncScope())
{
    await scope.ServiceProvider.GetRequiredService<StorageBroker>().Database.MigrateAsync();
}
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
section 1 above).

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

**PostgreSQL** — the provider carries these SQL Server behaviours over. Call
`ConfigureModel` last in `OnModelCreating`, so that it sees the whole model:

| In your model | On PostgreSQL |
|---|---|
| `DateTimeOffset` | Stored as `timestamptz` in microseconds. Dates sent to the database are converted to UTC first, because `timestamptz` accepts nothing else. A saved object gets its dates cut to the microsecond, so it matches a later read. |
| `byte[]` with `IsRowVersion()` | A `bytea` column. Omniport writes a new value on every insert and update, so two people changing the same record still get `DbUpdateConcurrencyException`. `ExecuteUpdate` and raw SQL bypass this. |
| Unique index with `HasFilter(null)` | `NULLS NOT DISTINCT` (PostgreSQL 15 or later), so empty values count as equal. |
| `HasFilter("[Name] IS NOT NULL")` | Square brackets become double quotes, and `[IsMain] = 1` on a `bool` becomes `"IsMain" = TRUE`. Other SQL Server syntax in a filter is not translated. |

Not carried over: `HasColumnType("nvarchar(max)")` (leave it out, since it is the
default for `string` on SQL Server), raw SQL, and comparing text without regard to
capitals, which SQL Server does by default and PostgreSQL does not.

Upgrading from 1.0.0 on PostgreSQL: add a migration if your model has row versions,
filtered indexes or unique indexes with `HasFilter(null)`.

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
