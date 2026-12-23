using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace Omniport.SqlServer
{
    public partial class SqlServerStorageBrokerProvider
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
#pragma warning disable EF1002 // The names come from the model and are delimited.
            List<TEntity> entities = await dbContext.Set<TEntity>()
                .FromSqlRaw($"SELECT * FROM {table} WITH (UPDLOCK, ROWLOCK) WHERE {key} = {{0}}", entityId)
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

            await dbContext.Database.ExecuteSqlAsync(
                $"""
                DECLARE @result int;
                EXEC @result = sp_getapplock
                    @Resource = {lockName}, @LockMode = 'Exclusive',
                    @LockOwner = 'Transaction', @LockTimeout = {milliseconds};
                IF @result < 0 THROW 50001, 'The named lock was not given in time.', 1;
                """,
                cancellationToken);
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
