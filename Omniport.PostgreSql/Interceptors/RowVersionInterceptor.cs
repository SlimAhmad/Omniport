using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Omniport.PostgreSql.Interceptors
{
    // Gives every added or changed row a new version, which SQL Server's rowversion does by itself.
    public class RowVersionInterceptor : SaveChangesInterceptor
    {
        public override InterceptionResult<int> SavingChanges(
            DbContextEventData eventData,
            InterceptionResult<int> result)
        {
            StampRowVersions(eventData.Context);

            return result;
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            StampRowVersions(eventData.Context);

            return ValueTask.FromResult(result);
        }

        public override void SaveChangesFailed(DbContextErrorEventData eventData) =>
            RestoreRowVersions(eventData.Context);

        public override Task SaveChangesFailedAsync(
            DbContextErrorEventData eventData,
            CancellationToken cancellationToken = default)
        {
            RestoreRowVersions(eventData.Context);

            return Task.CompletedTask;
        }

        private static void StampRowVersions(DbContext? dbContext)
        {
            if (dbContext is null)
            {
                return;
            }

            // Entity Framework looks for changes only after this interceptor has run.
            if (dbContext.ChangeTracker.AutoDetectChangesEnabled)
            {
                dbContext.ChangeTracker.DetectChanges();
            }

            foreach (PropertyEntry rowVersion in FindRowVersions(dbContext))
            {
                rowVersion.CurrentValue = Guid.NewGuid().ToByteArray();
            }
        }

        // The new version was never stored, so saving the same object again must compare with the old one.
        private static void RestoreRowVersions(DbContext? dbContext)
        {
            if (dbContext is null)
            {
                return;
            }

            foreach (PropertyEntry rowVersion in FindRowVersions(dbContext))
            {
                if (rowVersion.EntityEntry.State is EntityState.Modified)
                {
                    rowVersion.CurrentValue = rowVersion.OriginalValue;
                }
            }
        }

        private static List<PropertyEntry> FindRowVersions(DbContext dbContext) =>
            dbContext.ChangeTracker.Entries()
                .Where(entry => entry.State is EntityState.Added or EntityState.Modified)
                .SelectMany(entry => entry.Properties)
                .Where(property => property.Metadata.IsConcurrencyToken
                    && property.Metadata.ClrType == typeof(byte[]))
                .ToList();
    }
}
