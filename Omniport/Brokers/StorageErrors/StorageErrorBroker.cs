using System.Data.Common;
using EFxceptions.Brokers.DbErrors;

namespace Omniport.Brokers.StorageErrors
{
    internal class StorageErrorBroker : IDbErrorBroker<DbException>
    {
        private const int UnknownErrorCode = 0;
        private readonly Func<IStorageBrokerProvider> getStorageBrokerProvider;

        public StorageErrorBroker(Func<IStorageBrokerProvider> getStorageBrokerProvider) =>
            this.getStorageBrokerProvider = getStorageBrokerProvider;

        public int GetSqlErrorCode(DbException exception) =>
            this.getStorageBrokerProvider() is IStorageErrorProvider storageErrorProvider
                ? storageErrorProvider.GetErrorCode(exception)
                : UnknownErrorCode;
    }
}
