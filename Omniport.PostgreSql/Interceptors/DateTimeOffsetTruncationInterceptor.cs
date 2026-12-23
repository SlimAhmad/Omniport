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
            ConvertDateTimeOffsetParameters(command);

            return base.ReaderExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            ConvertDateTimeOffsetParameters(command);

            return base.ReaderExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override InterceptionResult<int> NonQueryExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result)
        {
            ConvertDateTimeOffsetParameters(command);

            return base.NonQueryExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            ConvertDateTimeOffsetParameters(command);

            return base.NonQueryExecutingAsync(command, eventData, result, cancellationToken);
        }

        public override InterceptionResult<object> ScalarExecuting(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<object> result)
        {
            ConvertDateTimeOffsetParameters(command);

            return base.ScalarExecuting(command, eventData, result);
        }

        public override ValueTask<InterceptionResult<object>> ScalarExecutingAsync(
            DbCommand command,
            CommandEventData eventData,
            InterceptionResult<object> result,
            CancellationToken cancellationToken = default)
        {
            ConvertDateTimeOffsetParameters(command);

            return base.ScalarExecutingAsync(command, eventData, result, cancellationToken);
        }

        private static void ConvertDateTimeOffsetParameters(DbCommand command)
        {
            foreach (DbParameter parameter in command.Parameters)
            {
                if (parameter.Value is DateTimeOffset dateTimeOffset)
                {
                    parameter.Value = ConvertToTimestamptz(dateTimeOffset);
                }
            }
        }

        private static DateTimeOffset ConvertToTimestamptz(DateTimeOffset dateTimeOffset)
        {
            long truncatedTicks =
                dateTimeOffset.Ticks - (dateTimeOffset.Ticks % MicrosecondPrecisionTicks);

            // Npgsql refuses any other offset than UTC. The moment in time stays the same.
            return new DateTimeOffset(truncatedTicks, dateTimeOffset.Offset).ToUniversalTime();
        }
    }
}
