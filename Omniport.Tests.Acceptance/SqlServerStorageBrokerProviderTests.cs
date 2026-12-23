using Omniport.Tests.Acceptance.Brokers;

namespace Omniport.Tests.Acceptance
{
    public class SqlServerStorageBrokerProviderTests(SqlServerFixture fixture)
        : StorageBrokerProviderTests(fixture), IClassFixture<SqlServerFixture>
    { }
}
