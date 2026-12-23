using Omniport.Tests.Acceptance.Brokers;

namespace Omniport.Tests.Acceptance
{
    // PostgreSQL 18 reports some errors with other codes than 17.
    public class PostgreSql18StorageBrokerProviderTests
        : StorageBrokerProviderTests, IClassFixture<PostgreSql18StorageServer>
    {
        public PostgreSql18StorageBrokerProviderTests(PostgreSql18StorageServer storageServer)
            : base(storageServer)
        { }
    }
}
