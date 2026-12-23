using Omniport.PostgreSql;
using Testcontainers.PostgreSql;

namespace Omniport.Tests.Acceptance.Brokers
{
    public class PostgreSqlStorageServer : StorageServer
    {
        private readonly PostgreSqlContainer container;

        public PostgreSqlStorageServer()
            : this("postgres:17")
        { }

        protected PostgreSqlStorageServer(string image) =>
            this.container = new PostgreSqlBuilder(image).Build();

        public override IStorageBrokerProvider CreateUnreachableProvider() =>
            new PostgreSqlStorageBrokerProvider(
                connectionString: "Host=127.0.0.1;Port=59999;Database=Omniport;"
                    + "Username=postgres;Password=NotUsed1;Timeout=1",
                migrationsAssembly: "Omniport.Tests.Acceptance");

        public override IStorageBrokerProvider CreateTransactionalProvider() =>
            new PostgreSqlStorageBrokerProvider(
                this.container.GetConnectionString(),
                migrationsAssembly: "Omniport.Tests.Acceptance");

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
