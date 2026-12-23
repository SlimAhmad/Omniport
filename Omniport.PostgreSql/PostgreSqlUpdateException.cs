using System.Data.Common;
using Microsoft.EntityFrameworkCore;

namespace Omniport.PostgreSql
{
    // A failed save with no EFxceptions counterpart. The database's error is in StorageException and not
    // in InnerException, because EFxceptions fails on an inner exception that isn't SQL Server's.
    public class PostgreSqlUpdateException : DbUpdateException
    {
        public PostgreSqlUpdateException(DbUpdateException dbUpdateException, DbException storageException)
            : base(
                $"{dbUpdateException.Message} {storageException.Message}",
                innerException: null,
                dbUpdateException.Entries) =>
                    StorageException = storageException;

        public DbException StorageException { get; }

        public override string ToString() =>
            $"{base.ToString()}{Environment.NewLine} ---> {StorageException}";
    }
}
