using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Omniport.SqlServer
{
    public class SqlServerStorageBrokerProvider : IStorageBrokerProvider, IStorageErrorProvider
    {
        private const int UnknownErrorCode = 0;
        private readonly string connectionString;
        private readonly string migrationsAssembly;
        private readonly bool isRetryOnFailureEnabled;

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
        {
            this.connectionString = connectionString;
            this.migrationsAssembly = migrationsAssembly;
            this.isRetryOnFailureEnabled = isRetryOnFailureEnabled;
        }

        public void Configure(DbContextOptionsBuilder optionsBuilder) =>
            optionsBuilder.UseSqlServer(
                this.connectionString,
                sqlOptions =>
                {
                    sqlOptions.MigrationsAssembly(this.migrationsAssembly);

                    if (this.isRetryOnFailureEnabled)
                    {
                        sqlOptions.EnableRetryOnFailure();
                    }
                });

        public void ConfigureModel(ModelBuilder modelBuilder)
        { }

        public void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        { }

        public int GetErrorCode(DbException dbException) =>
            dbException is SqlException sqlException
                ? sqlException.Number
                : UnknownErrorCode;
    }
}
