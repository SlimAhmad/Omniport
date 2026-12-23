using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Omniport.PostgreSql.Interceptors
{
    public class DateTimeOffsetTruncationInterceptor : DbCommandInterceptor
    {
        private const int MicrosecondPrecisionTicks = 10;

        public override InterceptionResult<DbDataReader> ReaderExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result)
        {
            TruncateDateTimeOffsetParameters(command);

            return base.ReaderExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            TruncateDateTimeOffsetParameters(command);

            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override InterceptionResult<int> NonQueryExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result)
        {
            TruncateDateTimeOffsetParameters(command);

            return base.NonQueryExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            TruncateDateTimeOffsetParameters(command);

            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override InterceptionResult<object> ScalarExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<object> result)
        {
            TruncateDateTimeOffsetParameters(command);

            return base.ScalarExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<object> result,
            CancellationToken cancellationToken = default)
        {
            TruncateDateTimeOffsetParameters(command);

            return base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
        }

        private static void TruncateDateTimeOffsetParameters(DbCommand command)
        {
            foreach (DbParameter parameter in command.Parameters)
            {
                if (parameter.Value is DateTimeOffset dateTimeOffset)
                {
                    parameter.Value = TruncateToMicroseconds(dateTimeOffset);
                }
            }
        }

        private static DateTimeOffset TruncateToMicroseconds(DateTimeOffset dateTimeOffset)
        {
            long truncatedTicks =
                dateTimeOffset.Ticks - (dateTimeOffset.Ticks % MicrosecondPrecisionTicks);

            // timestamptz holds an instant, and Npgsql refuses to write any offset but zero.
            return new DateTimeOffset(truncatedTicks, dateTimeOffset.Offset).ToUniversalTime();
        }
    }
}
