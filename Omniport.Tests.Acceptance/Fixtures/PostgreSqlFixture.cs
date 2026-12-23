using Omniport.PostgreSql;
using Omniport.Tests.Acceptance.Brokers;
using Testcontainers.PostgreSql;

namespace Omniport.Tests.Acceptance.Fixtures
{
    public class PostgreSqlFixture : IStorageFixture, IAsyncLifetime
    {
        private readonly PostgreSqlContainer container = new PostgreSqlBuilder("postgres:17").Build();

        public async Task InitializeAsync()
        {
            await this.container.StartAsync();
            await using StorageBroker storageBroker = CreateStorageBroker();
            await storageBroker.Database.EnsureCreatedAsync();
        }

        public async Task DisposeAsync() =>
            await this.container.DisposeAsync();

        public StorageBroker CreateStorageBroker() =>
            new StorageBroker(CreateProvider(this.container.GetConnectionString(), enableRetryOnFailure: true));

        public IStorageBrokerProvider CreateUnreachableProvider(bool enableRetryOnFailure) =>
            CreateProvider("Host=127.0.0.1;Port=59999;Database=Omniport;Username=postgres;Password=NotUsed1;Timeout=1", enableRetryOnFailure);

        private static IStorageBrokerProvider CreateProvider(string connectionString, bool enableRetryOnFailure) =>
            new PostgreSqlStorageBrokerProvider(
                connectionString,
                migrationsAssembly: "Omniport.Tests.Acceptance",
                enableRetryOnFailure);
    }
}
