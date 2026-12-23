using EFxceptions.Models.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Omniport.PostgreSql.Interceptors
{
    // EFxceptions reads SQL Server errors only, and fails with InvalidCastException on any other. This
    // throws its exceptions for PostgreSQL's errors before it sees them.
    public class ExceptionTranslationInterceptor : SaveChangesInterceptor
    {
        public override void SaveChangesFailed(DbContextErrorEventData eventData) =>
            Translate(eventData.Exception);

        public override Task SaveChangesFailedAsync(
            DbContextErrorEventData eventData,
            CancellationToken cancellationToken = default)
        {
            Translate(eventData.Exception);

            return Task.CompletedTask;
        }

        private static void Translate(Exception exception)
        {
            if (exception is not DbUpdateException { InnerException: NpgsqlException npgsqlException } dbUpdateException)
            {
                return;
            }

            string message = npgsqlException.Message;

            switch (npgsqlException.SqlState)
            {
                case PostgresErrorCodes.UndefinedColumn:
                    throw new InvalidColumnNameException(message);
                case PostgresErrorCodes.UndefinedTable:
                    throw new InvalidObjectNameException(message);
                case PostgresErrorCodes.ForeignKeyViolation:
                    throw new ForeignKeyConstraintConflictException(message);
                case PostgresErrorCodes.UniqueViolation when IsPrimaryKey(npgsqlException):
                    throw new DuplicateKeyException(message);
                case PostgresErrorCodes.UniqueViolation:
                    throw new DuplicateKeyWithUniqueIndexException(message);
                default:
                    throw new PostgreSqlUpdateException(dbUpdateException, npgsqlException);
            }
        }

        // PostgreSQL has one error for both. Entity Framework names primary keys PK_Table.
        private static bool IsPrimaryKey(NpgsqlException npgsqlException) =>
            npgsqlException is PostgresException { ConstraintName: string constraintName }
                && constraintName.StartsWith("PK_", StringComparison.Ordinal);
    }
}
