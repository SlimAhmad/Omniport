using Microsoft.EntityFrameworkCore;
using Omniport.MongoDb;

namespace Omniport.Tests.Unit
{
    public class MongoDbStorageBrokerProviderTests
    {
        [Fact]
        public void ShouldConfigureMongoExtensionForRemoteTarget()
        {
            var provider = new MongoDbStorageBrokerProvider(new MongoDbStorageBrokerOptions
            {
                ConnectionString = "mongodb://example.remote:27017",
                DatabaseName = "TestDb",
                TargetServerType = TargetServerType.Remote
            });

            var optionsBuilder = new DbContextOptionsBuilder();

            provider.Configure(optionsBuilder);

            bool hasMongoExtension = optionsBuilder.Options.Extensions
                .Any(extension => extension.GetType().Name.Contains("Mongo"));

            Assert.True(hasMongoExtension);
        }

        [Fact]
        public void ShouldConfigureMongoExtensionForLocalTarget()
        {
            var provider = new MongoDbStorageBrokerProvider(new MongoDbStorageBrokerOptions
            {
                DatabaseName = "TestDb",
                TargetServerType = TargetServerType.Local
            });

            var optionsBuilder = new DbContextOptionsBuilder();

            provider.Configure(optionsBuilder);

            bool hasMongoExtension = optionsBuilder.Options.Extensions
                .Any(extension => extension.GetType().Name.Contains("Mongo"));

            Assert.True(hasMongoExtension);
        }
    }
}
