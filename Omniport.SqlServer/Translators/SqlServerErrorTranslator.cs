using EFxceptions.Models.Exceptions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Omniport.SqlServer.Translators
{
    internal static class SqlServerErrorTranslator
    {
        private const int InvalidColumnName = 207;
        private const int InvalidObjectName = 208;
        private const int ForeignKeyConstraintConflict = 547;
        private const int DuplicateKeyWithUniqueIndex = 2601;
        private const int DuplicateKey = 2627;

        internal static Exception Translate(DbUpdateException dbUpdateException)
        {
            if (dbUpdateException.InnerException is not SqlException sqlException)
            {
                return dbUpdateException;
            }

            return sqlException.Number switch
            {
                InvalidColumnName => new InvalidColumnNameException(sqlException.Message),
                InvalidObjectName => new InvalidObjectNameException(sqlException.Message),

                ForeignKeyConstraintConflict =>
                    new ForeignKeyConstraintConflictException(sqlException.Message),

                DuplicateKeyWithUniqueIndex =>
                    new DuplicateKeyWithUniqueIndexException(sqlException.Message),

                DuplicateKey => new DuplicateKeyException(sqlException.Message),
                _ => dbUpdateException
            };
        }
    }
}
