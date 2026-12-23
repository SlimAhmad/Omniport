using Omniport.Tests.Acceptance.Fixtures;

namespace Omniport.Tests.Acceptance
{
    public class SqlServerStorageTests : StorageTests, IClassFixture<SqlServerFixture>
    {
        public SqlServerStorageTests(SqlServerFixture fixture)
            : base(fixture)
        { }
    }
}
