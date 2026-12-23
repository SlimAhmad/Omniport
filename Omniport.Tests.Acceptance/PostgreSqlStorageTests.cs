using Omniport.Tests.Acceptance.Fixtures;

namespace Omniport.Tests.Acceptance
{
    public class PostgreSqlStorageTests : StorageTests, IClassFixture<PostgreSqlFixture>
    {
        public PostgreSqlStorageTests(PostgreSqlFixture fixture)
            : base(fixture)
        { }
    }
}
