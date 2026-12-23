using Omniport.Tests.Acceptance.Brokers;

namespace Omniport.Tests.Acceptance
{
    public class SqlServerStorageBrokerProviderTests
        : StorageBrokerProviderTests, IClassFixture<SqlServerStorageServer>
    {
        public SqlServerStorageBrokerProviderTests(SqlServerStorageServer storageServer)
            : base(storageServer)
        { }
    }
}
