using Microsoft.EntityFrameworkCore;

namespace Omniport.SqlServer
{
    public class SqlServerStorageBrokerProvider : IStorageBrokerProvider
    {
        private readonly string connectionString;
        private readonly string migrationsAssembly;

        public SqlServerStorageBrokerProvider(
            string connectionString,
            string migrationsAssembly)
            : this(connectionString, migrationsAssembly, enableRetryOnFailure: false)
        { }

        public SqlServerStorageBrokerProvider(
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

        public SqlServerStorageBrokerProvider(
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
            optionsBuilder.UseSqlServer(
                this.connectionString,
                sqlOptions => sqlOptions.MigrationsAssembly(this.migrationsAssembly));

        public void ConfigureModel(ModelBuilder modelBuilder)
        { }

        public void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        { }
    }
}
