using System.Data.Common;
using EFxceptions.Brokers.DbErrors;
using EFxceptions.Services;
using Microsoft.EntityFrameworkCore;

namespace Omniport.Services.StorageErrors
{
    internal class StorageErrorService : IEFxceptionService
    {
        private readonly EFxceptionService<DbException> eFxceptionService;

        public StorageErrorService(IDbErrorBroker<DbException> errorBroker) =>
            this.eFxceptionService = new EFxceptionService<DbException>(errorBroker);

        public void ThrowMeaningfulException(DbUpdateException dbUpdateException)
        {
            // EFxceptions replaces an inner exception that no database raised with an
            // InvalidCastException, which hides the real cause.
            if (dbUpdateException.InnerException is not DbException)
            {
                throw dbUpdateException;
            }

            this.eFxceptionService.ThrowMeaningfulException(dbUpdateException);
        }
    }
}
