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

        public ValueTask<TEntity?> SelectByIdForUpdateAsync<TEntity>(
            DbContext dbContext,
            object entityId,
            CancellationToken cancellationToken = default)
                where TEntity : class =>
                    throw new NotSupportedException("Row locks are not supported on Cosmos DB.");

        public ValueTask LockAsync(
            DbContext dbContext,
            string lockName,
            TimeSpan timeout,
            CancellationToken cancellationToken = default) =>
                throw new NotSupportedException("Named locks are not supported on Cosmos DB.");
    }
}
