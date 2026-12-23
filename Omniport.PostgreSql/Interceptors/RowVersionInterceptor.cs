using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Omniport.PostgreSql.Interceptors
{
    // SQL Server fills a byte[] row version itself. PostgreSQL has no such type, so each save gives the
    // changed rows a new value, and EF Core still compares the value that was read.
    public class RowVersionInterceptor : SaveChangesInterceptor
    {
        private const int RowVersionLength = 8;

        public override InterceptionResult<int> SavingChanges(
            DbContextEventData eventData,
            InterceptionResult<int> result)
        {
            RenewRowVersions(eventData.Context);

            return base.SavingChanges(eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            RenewRowVersions(eventData.Context);

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }

        public override void SaveChangesFailed(DbContextErrorEventData eventData)
        {
            RestoreRowVersions(eventData.Context);
            base.SaveChangesFailed(eventData);
        }

        public override Task SaveChangesFailedAsync(
            DbContextErrorEventData eventData,
            CancellationToken cancellationToken = default)
        {
            RestoreRowVersions(eventData.Context);

            return base.SaveChangesFailedAsync(eventData, cancellationToken);
        }

        public override void SaveChangesCanceled(DbContextEventData eventData)
        {
            RestoreRowVersions(eventData.Context);
            base.SaveChangesCanceled(eventData);
        }

        public override Task SaveChangesCanceledAsync(
            DbContextEventData eventData,
            CancellationToken cancellationToken = default)
        {
            RestoreRowVersions(eventData.Context);

            return base.SaveChangesCanceledAsync(eventData, cancellationToken);
        }

        internal static bool IsRowVersion(IReadOnlyProperty property) =>
            property.IsConcurrencyToken && property.ClrType == typeof(byte[]);

        private static void RenewRowVersions(DbContext? context)
        {
            foreach (PropertyEntry rowVersion in FindRowVersions(context, EntityState.Added, EntityState.Modified))
            {
                rowVersion.CurrentValue = RandomNumberGenerator.GetBytes(RowVersionLength);
            }
        }

        // Without this, saving the same object again after a failure would compare a value never stored.
        private static void RestoreRowVersions(DbContext? context)
        {
            foreach (PropertyEntry rowVersion in FindRowVersions(context, EntityState.Modified))
            {
                rowVersion.CurrentValue = rowVersion.OriginalValue;
            }
        }

        private static List<PropertyEntry> FindRowVersions(DbContext? context, params EntityState[] entityStates)
        {
            if (context is null)
            {
                return [];
            }

            return context.ChangeTracker.Entries()
                .Where(entry => entityStates.Contains(entry.State))
                .SelectMany(entry => entry.Properties)
                .Where(property => IsRowVersion(property.Metadata))
                .ToList();
        }
    }
}
