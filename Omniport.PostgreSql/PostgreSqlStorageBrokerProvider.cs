using Microsoft.EntityFrameworkCore;
using Omniport.PostgreSql.Interceptors;

namespace Omniport.PostgreSql
{
    public class PostgreSqlStorageBrokerProvider : IStorageBrokerProvider
    {
        private readonly string connectionString;
        private readonly string migrationsAssembly;

        public PostgreSqlStorageBrokerProvider(
            string connectionString,
            string migrationsAssembly)
            : this(connectionString, migrationsAssembly, enableRetryOnFailure: false)
        { }

        public PostgreSqlStorageBrokerProvider(
            string connectionString,
            string migrationsAssembly,
            bool enableRetryOnFailure)
            : this(
                connectionString,
                migrationsAssembly,
                enableRetryOnFailure,
                maxRetryCount: 6,
                maxRetryDelay: TimeSpan.FromSeconds(30))
        { }

        public PostgreSqlStorageBrokerProvider(
            string connectionString,
            string migrationsAssembly,
            bool enableRetryOnFailure,
            int maxRetryCount,
            TimeSpan maxRetryDelay)
        {
            this.connectionString = connectionString;
            this.migrationsAssembly = migrationsAssembly;
        }

        public void Configure(DbContextOptionsBuilder optionsBuilder) =>
            optionsBuilder.UseNpgsql(
                this.connectionString,
                npgsqlOptions => npgsqlOptions.MigrationsAssembly(this.migrationsAssembly))
                .AddInterceptors(new DateTimeOffsetTruncationInterceptor());

        public void ConfigureModel(ModelBuilder modelBuilder)
        { }

        public void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
            configurationBuilder.Properties<DateTimeOffset>()
                .HaveColumnType("timestamptz")
                .HavePrecision(6);
    }
}
