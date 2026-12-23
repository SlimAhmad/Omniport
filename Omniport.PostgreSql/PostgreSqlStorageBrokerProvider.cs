using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Omniport.PostgreSql.Conventions;
using Omniport.PostgreSql.Interceptors;

namespace Omniport.PostgreSql
{
    public class PostgreSqlStorageBrokerProvider : IStorageBrokerProvider, IStorageErrorProvider
    {
        private readonly string connectionString;
        private readonly string migrationsAssembly;
        private readonly bool isRetryOnFailureEnabled;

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
        {
            this.connectionString = connectionString;
            this.migrationsAssembly = migrationsAssembly;
            this.isRetryOnFailureEnabled = isRetryOnFailureEnabled;
        }

        public void Configure(DbContextOptionsBuilder optionsBuilder) =>
            optionsBuilder.UseNpgsql(
                this.connectionString,
                npgsqlOptions =>
                {
                    npgsqlOptions.MigrationsAssembly(this.migrationsAssembly);

                    if (this.isRetryOnFailureEnabled)
                    {
                        npgsqlOptions.EnableRetryOnFailure();
                    }
                })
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
    }
}
