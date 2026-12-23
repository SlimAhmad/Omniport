using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;
using Omniport.PostgreSql.Conventions;
using Omniport.PostgreSql.ExecutionStrategies;
using Omniport.PostgreSql.Interceptors;

namespace Omniport.PostgreSql
{
    public partial class PostgreSqlStorageBrokerProvider : IStorageBrokerProvider, IStorageErrorProvider
    {
        private readonly string connectionString;
        private readonly string migrationsAssembly;
        private readonly bool isRetryOnFailureEnabled;
        private readonly int maxRetryCount;
        private readonly TimeSpan maxRetryDelay;

        public PostgreSqlStorageBrokerProvider(
            string connectionString,
            string migrationsAssembly)
            : this(connectionString, migrationsAssembly, isRetryOnFailureEnabled: false)
        { }

        /// <param name="isRetryOnFailureEnabled">
        /// Retries transient failures. Leave it off in a service that opens its own transactions, which
        /// EF Core refuses to combine with retries.
        /// </param>
        public PostgreSqlStorageBrokerProvider(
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

        public PostgreSqlStorageBrokerProvider(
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
            optionsBuilder.UseNpgsql(
                this.connectionString,
                npgsqlOptions =>
                    npgsqlOptions.MigrationsAssembly(this.migrationsAssembly)
                        .ExecutionStrategy(CreateExecutionStrategy))
                .AddInterceptors(
                    new DateTimeOffsetTruncationInterceptor(),
                    new EntityDateTruncationInterceptor());

        public void ConfigureModel(ModelBuilder modelBuilder)
        { }

        public void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        {
            configurationBuilder.Properties<DateTimeOffset>()
                .HaveColumnType("timestamptz")
                .HavePrecision(6);

            configurationBuilder.Conventions.Add(_ => new PostgreSqlModelConvention());
        }

        public int GetErrorCode(DbException dbException) =>
            dbException is PostgresException postgresException
                ? PostgreSqlErrorCodes.ToSqlServerErrorCode(postgresException)
                : PostgreSqlErrorCodes.Unknown;

        // Without retry, the provider's own strategy would hide an outage inside InvalidOperationException.
        private IExecutionStrategy CreateExecutionStrategy(ExecutionStrategyDependencies dependencies)
        {
            return this.isRetryOnFailureEnabled
                ? new PostgreSqlRetryStrategy(dependencies, this.maxRetryCount, this.maxRetryDelay)
                : new NonRetryingExecutionStrategy(dependencies);
        }
    }
}
