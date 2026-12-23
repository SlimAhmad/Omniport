using Microsoft.EntityFrameworkCore;
using Omniport.Cosmos;

namespace Omniport.Tests.Unit
{
    public class CosmosStorageBrokerProviderTests
    {
        [Fact]
        public void ShouldConfigureCosmosExtensionForRemoteTarget()
        {
            var provider = new CosmosStorageBrokerProvider(new CosmosStorageBrokerOptions
            {
                ConnectionString = "AccountEndpoint=https://example.documents.azure.com:443/;AccountKey=key==",
                DatabaseName = "TestDb",
                TargetServerType = TargetServerType.Remote
            });

            var optionsBuilder = new DbContextOptionsBuilder();

            provider.Configure(optionsBuilder);

            bool hasCosmosExtension = optionsBuilder.Options.Extensions
                .Any(extension => extension.GetType().Name.Contains("Cosmos"));

            Assert.True(hasCosmosExtension);
        }

        [Fact]
        public void ShouldConfigureCosmosExtensionForLocalTarget()
        {
            var provider = new CosmosStorageBrokerProvider(new CosmosStorageBrokerOptions
            {
                DatabaseName = "TestDb",
                TargetServerType = TargetServerType.Local
            });

            var optionsBuilder = new DbContextOptionsBuilder();

            provider.Configure(optionsBuilder);

            bool hasCosmosExtension = optionsBuilder.Options.Extensions
                .Any(extension => extension.GetType().Name.Contains("Cosmos"));

            Assert.True(hasCosmosExtension);
        }

        [Fact]
        public async Task ShouldThrowNotSupportedExceptionOnLocksAsync()
        {
            var provider = new CosmosStorageBrokerProvider(new CosmosStorageBrokerOptions());
            using var dbContext = new DbContext(new DbContextOptions<DbContext>());

            await Assert.ThrowsAsync<NotSupportedException>(async () =>
                await provider.LockAsync(dbContext, "lock", TimeSpan.FromSeconds(1)));

            await Assert.ThrowsAsync<NotSupportedException>(async () =>
                await provider.SelectByIdForUpdateAsync<object>(dbContext, Guid.NewGuid()));
        }
    }
}
