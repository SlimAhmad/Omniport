using Omniport.Exceptions;

namespace Omniport
{
    public static class StorageBrokerProviderFactory
    {
        public static IStorageBrokerProvider Create(
            string? storageBackend,
            IReadOnlyDictionary<string, Func<IStorageBrokerProvider>> storageBrokerProviders)
        {
            foreach ((string name, Func<IStorageBrokerProvider> createProvider) in storageBrokerProviders)
            {
                if (string.Equals(name, storageBackend, StringComparison.OrdinalIgnoreCase))
                {
                    return createProvider();
                }
            }

            string supportedBackends =
                string.Join(", ", storageBrokerProviders.Keys.Order(StringComparer.Ordinal));

            throw new InvalidStorageBackendException(
                message: $"Storage:Backend is '{storageBackend}'. Use one of: {supportedBackends}.");
        }
    }
}
