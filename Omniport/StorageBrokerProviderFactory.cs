using Omniport.Exceptions;

namespace Omniport
{
    public static class StorageBrokerProviderFactory
    {
        public static IStorageBrokerProvider Create(
            string? storageBackend,
            IReadOnlyDictionary<string, Func<IStorageBrokerProvider>> storageBrokerProviders) =>
                throw new NotImplementedException();
    }
}
