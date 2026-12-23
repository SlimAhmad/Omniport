using Microsoft.EntityFrameworkCore;

namespace Omniport
{
    public interface IStorageBrokerProvider
    {
        void Configure(DbContextOptionsBuilder optionsBuilder);
        void ConfigureModel(ModelBuilder modelBuilder);
        void ConfigureConventions(ModelConfigurationBuilder configurationBuilder);

        /// <summary>
        /// Selects one row by its key and keeps it locked until the current transaction ends.
        /// </summary>
        ValueTask<TEntity?> SelectByIdForUpdateAsync<TEntity>(
            DbContext dbContext,
            object entityId,
            CancellationToken cancellationToken = default)
                where TEntity : class =>
                    throw new NotSupportedException($"{GetType().Name} has no row locks.");

        /// <summary>
        /// Takes a named lock and keeps it until the current transaction ends. Throws the database's
        /// own <see cref="System.Data.Common.DbException"/> when the lock isn't given in time.
        /// </summary>
        ValueTask LockAsync(
            DbContext dbContext,
            string lockName,
            TimeSpan timeout,
            CancellationToken cancellationToken = default) =>
                throw new NotSupportedException($"{GetType().Name} has no named locks.");
    }
}
