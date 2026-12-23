using Microsoft.EntityFrameworkCore;

namespace Omniport
{
    // Takes the place of EFxceptionsContext, which understands SQL Server errors only. It throws the same
    // EFxceptions types, whichever provider is in use.
    public abstract class OmniportContext : DbContext
    {
        private readonly IStorageErrorTranslator? storageErrorTranslator;

        protected OmniportContext(IStorageBrokerProvider storageBrokerProvider) =>
            this.storageErrorTranslator = storageBrokerProvider as IStorageErrorTranslator;

        // DbContext's parameterless overloads call these two, so every save passes through here once.
        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            try
            {
                return base.SaveChanges(acceptAllChangesOnSuccess);
            }
            catch (DbUpdateException dbUpdateException)
                when (TryTranslate(dbUpdateException, out Exception translatedException))
            {
                throw translatedException;
            }
        }

        public override async Task<int> SaveChangesAsync(
            bool acceptAllChangesOnSuccess,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
            }
            catch (DbUpdateException dbUpdateException)
                when (TryTranslate(dbUpdateException, out Exception translatedException))
            {
                throw translatedException;
            }
        }

        private bool TryTranslate(DbUpdateException dbUpdateException, out Exception translatedException)
        {
            translatedException =
                this.storageErrorTranslator?.Translate(dbUpdateException) ?? dbUpdateException;

            return ReferenceEquals(translatedException, dbUpdateException) is false;
        }
    }
}
