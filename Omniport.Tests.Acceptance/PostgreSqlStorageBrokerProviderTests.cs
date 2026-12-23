using Omniport.Tests.Acceptance.Brokers;

namespace Omniport.Tests.Acceptance
{
    public class PostgreSqlStorageBrokerProviderTests(PostgreSqlFixture fixture)
        : StorageBrokerProviderTests(fixture), IClassFixture<PostgreSqlFixture>
    { }
}
