using EFxceptions.Models.Exceptions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Omniport.PostgreSql.Translators
{
    internal static class PostgreSqlErrorTranslator
    {
        internal static Exception Translate(DbUpdateException dbUpdateException)
        {
            if (dbUpdateException.InnerException is not PostgresException postgresException)
            {
                return dbUpdateException;
            }

            string message = postgresException.MessageText;

            return postgresException.SqlState switch
            {
                PostgresErrorCodes.UndefinedColumn => new InvalidColumnNameException(message),
                PostgresErrorCodes.UndefinedTable => new InvalidObjectNameException(message),

                // SQL Server reports these two under one number, so both map to one exception here as well.
                PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.CheckViolation =>
                    new ForeignKeyConstraintConflictException(message),

                PostgresErrorCodes.UniqueViolation when IsKey(dbUpdateException, postgresException) =>
                    new DuplicateKeyException(message),

                PostgresErrorCodes.UniqueViolation => new DuplicateKeyWithUniqueIndexException(message),
                _ => dbUpdateException
            };
        }

        // PostgreSQL has one error for a repeated key and a repeated index value. SQL Server has two.
        private static bool IsKey(DbUpdateException dbUpdateException, PostgresException postgresException)
        {
            return dbUpdateException.Entries
                .SelectMany(entry => entry.Metadata.GetKeys())
                .Any(key => key.GetName() == postgresException.ConstraintName);
        }
    }
}
