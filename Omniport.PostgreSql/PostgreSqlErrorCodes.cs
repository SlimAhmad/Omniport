using Npgsql;

namespace Omniport.PostgreSql
{
    internal static class PostgreSqlErrorCodes
    {
        internal const int Unknown = 0;
        private const int InvalidColumnName = 207;
        private const int InvalidObjectName = 208;
        private const int ForeignKeyConstraintConflict = 547;
        private const int DuplicateKeyWithUniqueIndex = 2601;
        private const int DuplicateKey = 2627;

        internal static int ToSqlServerErrorCode(PostgresException postgresException) =>
            postgresException.SqlState switch
            {
                PostgresErrorCodes.UndefinedColumn => InvalidColumnName,
                PostgresErrorCodes.UndefinedTable => InvalidObjectName,
                PostgresErrorCodes.ForeignKeyViolation => ForeignKeyConstraintConflict,

                // PostgreSQL 18 has its own code for a delete that a RESTRICT foreign key refuses.
                PostgresErrorCodes.RestrictViolation => ForeignKeyConstraintConflict,

                // SQL Server reports a failed check constraint under the same number as a foreign key.
                PostgresErrorCodes.CheckViolation => ForeignKeyConstraintConflict,
                PostgresErrorCodes.UniqueViolation => ToDuplicateKeyErrorCode(postgresException.ConstraintName),
                _ => Unknown
            };

        // PostgreSQL reports keys and unique indexes alike. EF Core names keys PK_ and AK_, and indexes IX_.
        private static int ToDuplicateKeyErrorCode(string? constraintName)
        {
            bool isKey = constraintName is not null
                && (constraintName.StartsWith("PK_", StringComparison.OrdinalIgnoreCase)
                    || constraintName.StartsWith("AK_", StringComparison.OrdinalIgnoreCase));

            return isKey ? DuplicateKey : DuplicateKeyWithUniqueIndex;
        }
    }
}
