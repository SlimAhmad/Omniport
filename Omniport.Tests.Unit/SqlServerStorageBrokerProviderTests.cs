using Microsoft.EntityFrameworkCore;
using Omniport.SqlServer;

namespace Omniport.Tests.Unit
{
    public class SqlServerStorageBrokerProviderTests
    {
        [Fact]
        public void ShouldConfigureSqlServerExtension()
        {
            var provider = new SqlServerStorageBrokerProvider(
                connectionString: "Server=localhost;Database=Test;Trusted_Connection=True;TrustServerCertificate=True",
                migrationsAssembly: "Omniport.Tests.Unit");

            var optionsBuilder = new DbContextOptionsBuilder();

            provider.Configure(optionsBuilder);

            bool hasSqlServerExtension = optionsBuilder.Options.Extensions
                .Any(extension => extension.GetType().Name.Contains("SqlServer"));

            Assert.True(hasSqlServerExtension);
        }
    }
}
