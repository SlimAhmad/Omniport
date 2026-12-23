using Omniport.PostgreSql;
using Testcontainers.PostgreSql;

namespace Omniport.Tests.Acceptance.Brokers
{
    public class PostgreSqlStorageServer : StorageServer
    {
        private readonly PostgreSqlContainer container =
            new PostgreSqlBuilder("postgres:17").Build();

        protected override async Task<IStorageBrokerProvider> StartAsync()
        {
            await this.container.StartAsync();

            return new PostgreSqlStorageBrokerProvider(
                this.container.GetConnectionString(),
                migrationsAssembly: "Omniport.Tests.Acceptance",
                isRetryOnFailureEnabled: true);
        }

        protected override async Task StopAsync() =>
            await this.container.DisposeAsync();
    }
}
