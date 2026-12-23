using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Omniport.PostgreSql.Interceptors
{
    /// <summary>
    /// Truncates the dates of the entities being saved. Without it a service returns a date with more
    /// digits than PostgreSQL stored, and comparing the two later (such as an unchanged CreatedDate)
    /// fails.
    /// </summary>
    internal class EntityDateTruncationInterceptor : SaveChangesInterceptor
    {
        public override InterceptionResult<int> SavingChanges(
            DbContextEventData eventData,
            InterceptionResult<int> result)
        {
            TruncateDates(eventData.Context);

            return base.SavingChanges(eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            TruncateDates(eventData.Context);

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        private static void TruncateDates(DbContext? context)
        {
            IEnumerable<EntityEntry> savedEntries = context?.ChangeTracker.Entries()
                .Where(entry => entry.State is EntityState.Added or EntityState.Modified) ?? [];

            foreach (PropertyEntry property in savedEntries.SelectMany(entry => entry.Properties))
            {
                // EF Core does not allow a key to change once it is tracked.
                if (property.Metadata.IsKey())
                {
                    continue;
                }

                if (property.CurrentValue is DateTimeOffset date && date != date.TruncateToMicroseconds())
                {
                    property.CurrentValue = date.TruncateToMicroseconds();
                }
                else if (property.CurrentValue is DateTime dateTime
                    && dateTime != dateTime.TruncateToMicroseconds())
                {
                    property.CurrentValue = dateTime.TruncateToMicroseconds();
                }
            }
        }
    }
}
