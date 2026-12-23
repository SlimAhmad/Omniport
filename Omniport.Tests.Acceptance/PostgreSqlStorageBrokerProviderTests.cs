using Omniport.Tests.Acceptance.Brokers;

namespace Omniport.Tests.Acceptance
{
    public class PostgreSqlStorageBrokerProviderTests
        : StorageBrokerProviderTests, IClassFixture<PostgreSqlStorageServer>
    {
        public PostgreSqlStorageBrokerProviderTests(PostgreSqlStorageServer storageServer)
            : base(storageServer)
        { }
    }
}
