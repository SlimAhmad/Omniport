using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Omniport.PostgreSql.Interceptors;

namespace Omniport.PostgreSql
{
    // Carries what a model written for SQL Server means over to PostgreSQL.
    internal static partial class PostgreSqlModelConfigurator
    {
        internal static void Configure(IMutableModel model)
        {
            foreach (IMutableEntityType entityType in model.GetEntityTypes())
            {
                ConfigureRowVersions(entityType);

                foreach (IMutableIndex index in entityType.GetDeclaredIndexes())
                {
                    ConfigureEmptyValues(index);
                    ConfigureFilter(entityType, index);
                }
            }
        }

        // RowVersionInterceptor supplies the value, so EF Core must send it rather than expect it back.
        private static void ConfigureRowVersions(IMutableEntityType entityType)
        {
            foreach (IMutableProperty property in entityType.GetDeclaredProperties()
                .Where(RowVersionInterceptor.IsRowVersion))
            {
                property.ValueGenerated = ValueGenerated.Never;
            }
        }

        // HasFilter(null) on SQL Server means that empty values count as equal. An index left to its default
        // skips them on SQL Server, which is already how PostgreSQL behaves.
        private static void ConfigureEmptyValues(IMutableIndex index)
        {
            IAnnotation? filter = index.FindAnnotation(RelationalAnnotationNames.Filter);

            if (index.IsUnique && filter is { Value: null })
            {
                index.SetAreNullsDistinct(false);
            }
        }

        private static void ConfigureFilter(IMutableEntityType entityType, IMutableIndex index)
        {
            string? filter = index.GetFilter();

            if (string.IsNullOrWhiteSpace(filter))
            {
                return;
            }

            HashSet<string> booleanColumns = entityType.GetProperties()
                .Where(property => (Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType) == typeof(bool))
                .Select(property => property.GetColumnName())
                .ToHashSet();

            string booleanFilter = BooleanComparison().Replace(filter, match =>
            {
                string column = match.Groups["column"].Value;

                if (booleanColumns.Contains(column) is false)
                {
                    return match.Value;
                }

                string value = match.Groups["value"].Value == "1" ? "TRUE" : "FALSE";

                return $"[{column}] {match.Groups["operator"].Value} {value}";
            });

            index.SetFilter(BracketedName().Replace(booleanFilter, "\"${name}\""));
        }

        [GeneratedRegex(@"\[(?<column>[^\]]+)\]\s*(?<operator>=|<>)\s*(?<value>[01])\b")]
        private static partial Regex BooleanComparison();

        [GeneratedRegex(@"\[(?<name>[A-Za-z_][^\]]*)\]")]
        private static partial Regex BracketedName();
    }
}
