using Omniport.Tests.Acceptance.Brokers;

namespace Omniport.Tests.Acceptance.Fixtures
{
    public interface IStorageFixture
    {
        StorageBroker CreateStorageBroker();
        IStorageBrokerProvider CreateUnreachableProvider(bool isRetryOnFailureEnabled);
    }
}
