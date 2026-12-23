namespace Omniport.PostgreSql.Interceptors
{
    internal static class DateTimeOffsetExtensions
    {
        internal static DateTimeOffset TruncateToMicroseconds(this DateTimeOffset dateTimeOffset) =>
            dateTimeOffset.AddTicks(-(dateTimeOffset.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}
