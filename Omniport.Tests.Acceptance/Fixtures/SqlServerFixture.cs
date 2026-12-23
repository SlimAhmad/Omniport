using Omniport.SqlServer;
using Omniport.Tests.Acceptance.Brokers;
using Testcontainers.MsSql;

namespace Omniport.Tests.Acceptance.Fixtures
{
    public class SqlServerFixture : IStorageFixture, IAsyncLifetime
    {
        private readonly MsSqlContainer container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

        public async Task InitializeAsync()
        {
            await this.container.StartAsync();
            await using StorageBroker storageBroker = CreateStorageBroker();
            await storageBroker.Database.EnsureCreatedAsync();
        }

        public async Task DisposeAsync() =>
            await this.container.DisposeAsync();

        public StorageBroker CreateStorageBroker() =>
            new StorageBroker(CreateProvider(this.container.GetConnectionString(), isRetryOnFailureEnabled: true));

        public IStorageBrokerProvider CreateUnreachableProvider(bool isRetryOnFailureEnabled) =>
            CreateProvider("Server=127.0.0.1,59999;Database=Omniport;User Id=sa;Password=NotUsed1;Connect Timeout=1;ConnectRetryCount=0;TrustServerCertificate=True", isRetryOnFailureEnabled);

        private static IStorageBrokerProvider CreateProvider(string connectionString, bool isRetryOnFailureEnabled) =>
            new SqlServerStorageBrokerProvider(
                connectionString,
                migrationsAssembly: "Omniport.Tests.Acceptance",
                isRetryOnFailureEnabled);
    }
}
