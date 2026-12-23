using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Omniport.SqlServer.ExecutionStrategies;
using Omniport.SqlServer.Translators;

namespace Omniport.SqlServer
{
    public class SqlServerStorageBrokerProvider : IStorageBrokerProvider, IStorageErrorTranslator
    {
        private readonly string connectionString;
        private readonly string migrationsAssembly;
        private readonly bool isRetryOnFailureEnabled;
        private readonly int maxRetryCount;
        private readonly TimeSpan maxRetryDelay;

        public SqlServerStorageBrokerProvider(
            string connectionString,
            string migrationsAssembly)
            : this(connectionString, migrationsAssembly, isRetryOnFailureEnabled: false)
        { }

        public SqlServerStorageBrokerProvider(
            string connectionString,
            string migrationsAssembly,
            bool isRetryOnFailureEnabled)
            : this(
                connectionString,
                migrationsAssembly,
                isRetryOnFailureEnabled,
                maxRetryCount: 6,
                maxRetryDelay: TimeSpan.FromSeconds(30))
        { }

        public SqlServerStorageBrokerProvider(
            string connectionString,
            string migrationsAssembly,
            bool isRetryOnFailureEnabled,
            int maxRetryCount,
            TimeSpan maxRetryDelay)
        {
            this.connectionString = connectionString;
            this.migrationsAssembly = migrationsAssembly;
            this.isRetryOnFailureEnabled = isRetryOnFailureEnabled;
            this.maxRetryCount = maxRetryCount;
            this.maxRetryDelay = maxRetryDelay;
        }

        public void Configure(DbContextOptionsBuilder optionsBuilder) =>
            optionsBuilder.UseSqlServer(
                this.connectionString,
                sqlOptions =>
                    sqlOptions.MigrationsAssembly(this.migrationsAssembly)
                        .ExecutionStrategy(CreateExecutionStrategy));

        public void ConfigureModel(ModelBuilder modelBuilder)
        { }

        public void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        { }

        public Exception Translate(DbUpdateException dbUpdateException) =>
            SqlServerErrorTranslator.Translate(dbUpdateException);

        // Without retry, the provider's own strategy would hide an outage inside InvalidOperationException.
        private IExecutionStrategy CreateExecutionStrategy(ExecutionStrategyDependencies dependencies)
        {
            return this.isRetryOnFailureEnabled
                ? new SqlServerRetryStrategy(dependencies, this.maxRetryCount, this.maxRetryDelay)
                : new NonRetryingExecutionStrategy(dependencies);
        }
    }
}
