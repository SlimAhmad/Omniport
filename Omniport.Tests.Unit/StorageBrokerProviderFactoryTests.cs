using Microsoft.EntityFrameworkCore;
using Omniport.Exceptions;
using Omniport.PostgreSql;
using Omniport.SqlServer;

namespace Omniport.Tests.Unit
{
    public class StorageBrokerProviderFactoryTests
    {
        private static readonly Dictionary<string, Func<IStorageBrokerProvider>> storageBrokerProviders =
            new Dictionary<string, Func<IStorageBrokerProvider>>
            {
                ["SqlServer"] = () => new SqlServerStorageBrokerProvider(
                    connectionString: "Server=localhost",
                    migrationsAssembly: "Service.SqlServer"),

                ["PostgreSql"] = () => new PostgreSqlStorageBrokerProvider(
                    connectionString: "Host=localhost",
                    migrationsAssembly: "Service.PostgreSql")
            };

        [Theory]
        [InlineData("SqlServer", typeof(SqlServerStorageBrokerProvider))]
        [InlineData("PostgreSql", typeof(PostgreSqlStorageBrokerProvider))]
        [InlineData("postgresql", typeof(PostgreSqlStorageBrokerProvider))]
        public void ShouldCreateProviderForStorageBackend(string storageBackend, Type expectedType)
        {
            IStorageBrokerProvider actualProvider =
                StorageBrokerProviderFactory.Create(storageBackend, storageBrokerProviders);

            Assert.IsType(expectedType, actualProvider);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData(" ")]
        [InlineData("Postgres")]
        public void ShouldThrowOnCreateIfStorageBackendIsMissingOrUnknown(string? invalidStorageBackend)
        {
            InvalidStorageBackendException actualException =
                Assert.Throws<InvalidStorageBackendException>(() =>
                    StorageBrokerProviderFactory.Create(invalidStorageBackend, storageBrokerProviders));

            Assert.Equal(
                expected: $"Storage:Backend is '{invalidStorageBackend}'. Use one of: PostgreSql, SqlServer.",
                actual: actualException.Message);
        }
    }
}
