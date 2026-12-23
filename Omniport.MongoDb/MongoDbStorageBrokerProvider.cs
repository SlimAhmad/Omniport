using Microsoft.EntityFrameworkCore;
using MongoDB.Driver;

namespace Omniport.MongoDb
{
    public class MongoDbStorageBrokerProvider : IStorageBrokerProvider
    {
        private readonly MongoDbStorageBrokerOptions options;

        public MongoDbStorageBrokerProvider(MongoDbStorageBrokerOptions options) =>
            this.options = options;

        public void Configure(DbContextOptionsBuilder optionsBuilder)
        {
            string connectionString = this.options.TargetServerType == TargetServerType.Local
                ? this.options.LocalConnectionString
                : this.options.ConnectionString;

            var client = new MongoClient(connectionString);

            optionsBuilder.UseMongoDB(client, this.options.DatabaseName);
        }

        public void ConfigureModel(ModelBuilder modelBuilder)
        { }

        public void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        { }
    }
}
