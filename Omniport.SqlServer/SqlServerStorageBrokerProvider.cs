using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Omniport.SqlServer.ExecutionStrategies;

namespace Omniport.SqlServer
{
    public partial class SqlServerStorageBrokerProvider : IStorageBrokerProvider, IStorageErrorProvider
    {
        private const int UnknownErrorCode = 0;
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

        /// <param name="isRetryOnFailureEnabled">
        /// Retries transient failures. Leave it off in a service that opens its own transactions, which
        /// EF Core refuses to combine with retries.
        /// </param>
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

        public int GetErrorCode(DbException dbException) =>
            dbException is SqlException sqlException
                ? sqlException.Number
                : UnknownErrorCode;

        // Without retry, the provider's own strategy would hide an outage inside InvalidOperationException.
        private IExecutionStrategy CreateExecutionStrategy(ExecutionStrategyDependencies dependencies)
        {
            return this.isRetryOnFailureEnabled
                ? new SqlServerRetryStrategy(dependencies, this.maxRetryCount, this.maxRetryDelay)
                : new NonRetryingExecutionStrategy(dependencies);
        }
    }
}
