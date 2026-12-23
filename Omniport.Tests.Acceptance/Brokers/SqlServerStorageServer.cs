using Omniport.SqlServer;
using Testcontainers.MsSql;

namespace Omniport.Tests.Acceptance.Brokers
{
    public class SqlServerStorageServer : StorageServer
    {
        private readonly MsSqlContainer container =
            new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();

        public override IStorageBrokerProvider CreateUnreachableProvider() =>
            new SqlServerStorageBrokerProvider(
                connectionString: "Server=127.0.0.1,59999;Database=Omniport;User Id=sa;"
                    + "Password=NotUsed1;Connect Timeout=1;ConnectRetryCount=0;TrustServerCertificate=True",
                migrationsAssembly: "Omniport.Tests.Acceptance");

        public override IStorageBrokerProvider CreateTransactionalProvider() =>
            new SqlServerStorageBrokerProvider(
                this.container.GetConnectionString(),
                migrationsAssembly: "Omniport.Tests.Acceptance");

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
