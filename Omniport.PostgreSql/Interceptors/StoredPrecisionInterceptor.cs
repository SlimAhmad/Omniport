using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Omniport.PostgreSql.Interceptors
{
    // Gives the saved object the date that PostgreSQL will store. Otherwise the object keeps a finer value
    // than a later read returns, and comparing the two, as a service does on modify, fails.
    public class StoredPrecisionInterceptor : SaveChangesInterceptor
    {
        private const int MicrosecondPrecisionTicks = 10;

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
            if (context is null)
            {
                return;
            }

            List<PropertyEntry> properties = context.ChangeTracker.Entries()
                .Where(entry => entry.State is EntityState.Added or EntityState.Modified)
                .SelectMany(entry => entry.Properties)
                .Where(property => property.Metadata.IsKey() is false)
                .ToList();

            foreach (PropertyEntry property in properties)
            {
                switch (property.CurrentValue)
                {
                    case DateTimeOffset date when date.Ticks % MicrosecondPrecisionTicks != 0:
                        property.CurrentValue = date.AddTicks(-(date.Ticks % MicrosecondPrecisionTicks));
                        break;

                    case DateTime date when date.Ticks % MicrosecondPrecisionTicks != 0:
                        property.CurrentValue = date.AddTicks(-(date.Ticks % MicrosecondPrecisionTicks));
                        break;
                }
            }
        }
    }
}
