using Omniport.PostgreSql;
using Testcontainers.PostgreSql;

namespace Omniport.Tests.Acceptance.Brokers
{
    public sealed class PostgreSqlFixture : ProviderFixture
    {
        private readonly PostgreSqlContainer container =
            new PostgreSqlBuilder("postgres:18").Build();

        protected override async Task<string> StartAsync()
        {
            await this.container.StartAsync();

            return this.container.GetConnectionString();
        }

        protected override Task StopAsync() =>
            this.container.DisposeAsync().AsTask();

        public override IStorageBrokerProvider CreateProvider(bool enableRetryOnFailure = false) =>
            new PostgreSqlStorageBrokerProvider(
                ConnectionString,
                migrationsAssembly: "Omniport.Tests.Acceptance",
                enableRetryOnFailure);
    }
}
