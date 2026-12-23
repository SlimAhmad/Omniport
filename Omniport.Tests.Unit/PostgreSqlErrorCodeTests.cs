using Npgsql;
using Omniport.PostgreSql;

namespace Omniport.Tests.Unit
{
    public class PostgreSqlErrorCodeTests
    {
        [Theory]
        [InlineData("23505", "PK_Accounts", 2627)]
        [InlineData("23505", "AK_Accounts_Email", 2627)]
        [InlineData("23505", "IX_Accounts_Email", 2601)]
        [InlineData("23505", null, 2601)]
        [InlineData("23503", "FK_Accounts_Accounts_ParentId", 547)]
        [InlineData("23001", "FK_Accounts_Accounts_ParentId", 547)]
        [InlineData("23514", "CK_Accounts_Balance", 547)]
        [InlineData("42703", null, 207)]
        [InlineData("42P01", null, 208)]
        [InlineData("40001", null, 0)]
        public void ShouldMapSqlStateToSqlServerErrorCode(
            string sqlState,
            string? constraintName,
            int expectedErrorCode)
        {
            var provider = new PostgreSqlStorageBrokerProvider(
                connectionString: "Host=localhost",
                migrationsAssembly: "Omniport.Tests.Unit");

            var postgresException = new PostgresException(
                messageText: "error",
                severity: "ERROR",
                invariantSeverity: "ERROR",
                sqlState: sqlState,
                constraintName: constraintName);

            Assert.Equal(expectedErrorCode, provider.GetErrorCode(postgresException));
        }
    }
}
