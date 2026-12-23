using Omniport.SqlServer;
using Testcontainers.MsSql;

namespace Omniport.Tests.Acceptance.Brokers
{
    public sealed class SqlServerFixture : ProviderFixture
    {
        private readonly MsSqlContainer container =
            new MsSqlBuilder("mcr.microsoft.com/mssql/server:2025-latest").Build();

        protected override async Task<string> StartAsync()
        {
            await this.container.StartAsync();

            return this.container.GetConnectionString().Replace("Database=master", "Database=omniport");
        }

        protected override Task StopAsync() =>
            this.container.DisposeAsync().AsTask();

        public override IStorageBrokerProvider CreateProvider(bool enableRetryOnFailure = false) =>
            new SqlServerStorageBrokerProvider(
                ConnectionString,
                migrationsAssembly: "Omniport.Tests.Acceptance",
                enableRetryOnFailure);
    }
}
