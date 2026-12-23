namespace Omniport.Tests.Acceptance.Brokers
{
    public abstract class StorageServer : IAsyncLifetime
    {
        public IStorageBrokerProvider StorageBrokerProvider { get; private set; } = null!;

        public async Task InitializeAsync()
        {
            this.StorageBrokerProvider = await StartAsync();
            await using var storageBroker = new AccountStorageBroker(this.StorageBrokerProvider);
            await storageBroker.Database.EnsureCreatedAsync();
        }

        public async Task DisposeAsync() =>
            await StopAsync();

        public abstract IStorageBrokerProvider CreateUnreachableProvider();
        public abstract IStorageBrokerProvider CreateTransactionalProvider();
        protected abstract Task<IStorageBrokerProvider> StartAsync();
        protected abstract Task StopAsync();
    }
}
