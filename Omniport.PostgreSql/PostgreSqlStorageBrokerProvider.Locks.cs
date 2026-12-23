using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace Omniport.PostgreSql
{
    public partial class PostgreSqlStorageBrokerProvider
    {
        public async ValueTask<TEntity?> SelectByIdForUpdateAsync<TEntity>(
            DbContext dbContext,
            object entityId,
            CancellationToken cancellationToken = default)
                where TEntity : class
        {
            ValidateTransaction(dbContext);
            (string table, string key) = GetTableAndKey<TEntity>(dbContext);

            // Without tracking, because a tracked copy would hide what another transaction just changed.
            // * leaves out xmin, the system column that holds the row version.
#pragma warning disable EF1002 // The names come from the model and are delimited.
            List<TEntity> entities = await dbContext.Set<TEntity>()
                .FromSqlRaw($"SELECT *, xmin FROM {table} WHERE {key} = {{0}} FOR UPDATE", entityId)
                .AsNoTracking()
                .ToListAsync(cancellationToken);
#pragma warning restore EF1002

            return entities.SingleOrDefault();
        }

        public async ValueTask LockAsync(
            DbContext dbContext,
            string lockName,
            TimeSpan timeout,
            CancellationToken cancellationToken = default)
        {
            ValidateTransaction(dbContext);
            int milliseconds = (int)timeout.TotalMilliseconds;

            // The transaction gets its own lock timeout back, or later row locks would use this one.
            string previousTimeout = await dbContext.Database
                .SqlQuery<string>($"SELECT current_setting('lock_timeout') AS \"Value\"")
                .SingleAsync(cancellationToken);

            string lockTimeout = $"{milliseconds}ms";

            await dbContext.Database.ExecuteSqlAsync(
                $"SELECT set_config('lock_timeout', {lockTimeout}, true)", cancellationToken);

            await dbContext.Database.ExecuteSqlAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({lockName}, 0))", cancellationToken);

            await dbContext.Database.ExecuteSqlAsync(
                $"SELECT set_config('lock_timeout', {previousTimeout}, true)", cancellationToken);
        }

        // Both kinds of lock last as long as the transaction, so without one they would protect nothing.
        private static void ValidateTransaction(DbContext dbContext)
        {
            if (dbContext.Database.CurrentTransaction is null)
            {
                throw new InvalidOperationException("Begin a transaction before taking a lock.");
            }
        }

        private static (string Table, string Key) GetTableAndKey<TEntity>(DbContext dbContext)
        {
            IEntityType entityType = dbContext.Model.FindEntityType(typeof(TEntity))
                ?? throw new InvalidOperationException(
                    $"{typeof(TEntity).Name} is not part of the model.");

            StoreObjectIdentifier table =
                StoreObjectIdentifier.Create(entityType, StoreObjectType.Table)
                    ?? throw new InvalidOperationException(
                        $"{typeof(TEntity).Name} is not stored in a table.");

            if (entityType.FindPrimaryKey()?.Properties is not [IProperty keyProperty])
            {
                throw new InvalidOperationException(
                    $"{typeof(TEntity).Name} needs a key of exactly one property.");
            }

            var sqlGenerationHelper = dbContext.GetService<ISqlGenerationHelper>();

            return (
                sqlGenerationHelper.DelimitIdentifier(table.Name, table.Schema),
                sqlGenerationHelper.DelimitIdentifier(keyProperty.GetColumnName(table)!));
        }
    }
}
