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
