using Microsoft.EntityFrameworkCore;
using Omniport.PostgreSql.Interceptors;

namespace Omniport.PostgreSql
{
    public partial class PostgreSqlStorageBrokerProvider : IStorageBrokerProvider
    {
        private readonly string connectionString;
        private readonly string migrationsAssembly;
        private readonly bool enableRetryOnFailure;

        public PostgreSqlStorageBrokerProvider(
            string connectionString,
            string migrationsAssembly,
            bool enableRetryOnFailure = false)
        {
            this.connectionString = connectionString;
            this.migrationsAssembly = migrationsAssembly;
            this.enableRetryOnFailure = enableRetryOnFailure;
            MigrationsAssemblies.Register(migrationsAssembly);
        }

        // The exception interceptor throws, so it comes last: the ones after it would not run.
        public void Configure(DbContextOptionsBuilder optionsBuilder) =>
            optionsBuilder.UseNpgsql(
                this.connectionString,
                npgsqlOptions =>
                {
                    npgsqlOptions.MigrationsAssembly(this.migrationsAssembly);

                    if (this.enableRetryOnFailure)
                    {
                        npgsqlOptions.EnableRetryOnFailure();
                    }
                })
                .AddInterceptors(
                    new DateTimeOffsetTruncationInterceptor(),
                    new RowVersionInterceptor(),
                    new ExceptionTranslationInterceptor());

        public void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
            configurationBuilder.Properties<DateTimeOffset>()
                .HaveColumnType("timestamptz")
                .HavePrecision(6);
    }
}
