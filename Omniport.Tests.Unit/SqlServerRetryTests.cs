using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Omniport.SqlServer;

namespace Omniport.Tests.Unit
{
    public class SqlServerRetryTests
    {
        private sealed class TestDbContext : DbContext
        {
            private readonly IStorageBrokerProvider storageBrokerProvider;

            public TestDbContext(IStorageBrokerProvider storageBrokerProvider) =>
                this.storageBrokerProvider = storageBrokerProvider;

            protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
                this.storageBrokerProvider.Configure(optionsBuilder);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void ShouldRetryOnFailureOnlyIfEnabled(bool isRetryOnFailureEnabled)
        {
            using var context = new TestDbContext(new SqlServerStorageBrokerProvider(
                connectionString: "Server=localhost",
                migrationsAssembly: "Omniport.Tests.Unit",
                isRetryOnFailureEnabled));

            IExecutionStrategy executionStrategy = context.Database.CreateExecutionStrategy();

            Assert.Equal(isRetryOnFailureEnabled, executionStrategy.RetriesOnFailure);
        }

        [Fact]
        public async Task ShouldThrowLastErrorOnceRetriesRunOutAsync()
        {
            using var context = new TestDbContext(new SqlServerStorageBrokerProvider(
                connectionString: "Server=localhost",
                migrationsAssembly: "Omniport.Tests.Unit",
                isRetryOnFailureEnabled: true,
                maxRetryCount: 1,
                maxRetryDelay: TimeSpan.Zero));

            IExecutionStrategy executionStrategy = context.Database.CreateExecutionStrategy();
            var timeoutException = new TimeoutException();

            TimeoutException actualAsyncException = await Assert.ThrowsAsync<TimeoutException>(() =>
                executionStrategy.ExecuteAsync(() => Task.FromException(timeoutException)));

            TimeoutException actualException = Assert.Throws<TimeoutException>(() =>
                executionStrategy.Execute(() => { throw timeoutException; }));

            Assert.Same(timeoutException, actualAsyncException);
            Assert.Same(timeoutException, actualException);
        }
    }
}
