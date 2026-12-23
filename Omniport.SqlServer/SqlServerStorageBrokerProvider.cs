using Microsoft.EntityFrameworkCore;

namespace Omniport.SqlServer
{
    public partial class SqlServerStorageBrokerProvider : IStorageBrokerProvider
    {
        private readonly string connectionString;
        private readonly string migrationsAssembly;
        private readonly bool enableRetryOnFailure;

        public SqlServerStorageBrokerProvider(
            string connectionString,
            string migrationsAssembly,
            bool enableRetryOnFailure = false)
        {
            this.connectionString = connectionString;
            this.migrationsAssembly = migrationsAssembly;
            this.enableRetryOnFailure = enableRetryOnFailure;
            MigrationsAssemblies.Register(migrationsAssembly);
        }

        public void Configure(DbContextOptionsBuilder optionsBuilder) =>
            optionsBuilder.UseSqlServer(
                this.connectionString,
                sqlOptions =>
                {
                    sqlOptions.MigrationsAssembly(this.migrationsAssembly);

                    if (this.enableRetryOnFailure)
                    {
                        sqlOptions.EnableRetryOnFailure();
                    }
                });

        public void ConfigureModel(ModelBuilder modelBuilder)
        { }

        public void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        { }
    }
}
