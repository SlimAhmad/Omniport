using Omniport.SqlServer;
using Testcontainers.MsSql;

namespace Omniport.Tests.Acceptance.Brokers
{
    public class SqlServerStorageServer : StorageServer
    {
        private readonly MsSqlContainer container =
            new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

        protected override async Task<IStorageBrokerProvider> StartAsync()
        {
            await this.container.StartAsync();

            return new SqlServerStorageBrokerProvider(
                this.container.GetConnectionString(),
                migrationsAssembly: "Omniport.Tests.Acceptance",
                isRetryOnFailureEnabled: true);
        }

        protected override async Task StopAsync() =>
            await this.container.DisposeAsync();
    }
}
