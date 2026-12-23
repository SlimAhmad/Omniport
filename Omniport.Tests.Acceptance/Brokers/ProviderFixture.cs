namespace Omniport.Tests.Acceptance.Brokers
{
    // One real database for each provider, in a container. It needs Docker.
    public abstract class ProviderFixture : IAsyncLifetime
    {
        protected string ConnectionString { get; private set; } = string.Empty;

        public abstract IStorageBrokerProvider CreateProvider(bool enableRetryOnFailure = false);
        protected abstract Task<string> StartAsync();
        protected abstract Task StopAsync();

        public StorageBroker CreateStorageBroker(bool enableRetryOnFailure = false) =>
            new(CreateProvider(enableRetryOnFailure));

        public async Task InitializeAsync()
        {
            ConnectionString = await StartAsync();
            await using StorageBroker storageBroker = CreateStorageBroker();
            await storageBroker.Database.EnsureCreatedAsync();
        }

        public Task DisposeAsync() =>
            StopAsync();
    }
}
