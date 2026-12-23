using Microsoft.EntityFrameworkCore;

namespace Omniport.Cosmos
{
    public class CosmosStorageBrokerProvider : IStorageBrokerProvider
    {
        private readonly CosmosStorageBrokerOptions options;

        public CosmosStorageBrokerProvider(CosmosStorageBrokerOptions options) =>
            this.options = options;

        public void Configure(DbContextOptionsBuilder optionsBuilder)
        {
            if (this.options.TargetServerType == TargetServerType.Local)
            {
                optionsBuilder.UseCosmos(
                    this.options.LocalEmulatorEndpoint,
                    this.options.LocalEmulatorKey,
                    this.options.DatabaseName);
            }
            else
            {
                optionsBuilder.UseCosmos(
                    this.options.ConnectionString,
                    this.options.DatabaseName);
            }
        }

        public void ConfigureModel(ModelBuilder modelBuilder)
        { }

        public void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
        { }
    }
}
