using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Omniport.PostgreSql
{
    public partial class PostgreSqlStorageBrokerProvider
    {
        private const string CaseInsensitiveCollation = "omniport_case_insensitive";

        // Makes a model written for SQL Server behave the same on PostgreSQL.
        public void ConfigureModel(ModelBuilder modelBuilder)
        {
            // Ignores letter case and keeps accents apart, like SQL Server's default collation.
            modelBuilder.HasCollation(
                name: CaseInsensitiveCollation,
                locale: "und-u-ks-level2",
                provider: "icu",
                deterministic: false);

            foreach (IMutableEntityType entityType in modelBuilder.Model.GetEntityTypes())
            {
                foreach (IMutableProperty property in entityType.GetDeclaredProperties())
                {
                    ConfigureCollation(entityType, property);
                    ConfigureRowVersion(property);
                }

                foreach (IMutableIndex index in entityType.GetDeclaredIndexes())
                {
                    ConfigureFilter(entityType, index);
                }
            }
        }

        private static void ConfigureCollation(IMutableEntityType entityType, IMutableProperty property)
        {
            Type storedType = property.GetValueConverter()?.ProviderClrType
                ?? property.GetProviderClrType()
                ?? property.ClrType;

            string? columnType = property.FindAnnotation(RelationalAnnotationNames.ColumnType)?.Value as string;

            bool isText = columnType is null
                || columnType.StartsWith("text", StringComparison.OrdinalIgnoreCase)
                || columnType.StartsWith("varchar", StringComparison.OrdinalIgnoreCase)
                || columnType.StartsWith("character varying", StringComparison.OrdinalIgnoreCase);

            if (storedType == typeof(string)
                && isText
                && entityType.IsMappedToJson() is false
                && property.GetCollation() is null)
            {
                property.SetCollation(CaseInsensitiveCollation);
            }
        }

        // PostgreSQL has no rowversion type: RowVersionInterceptor writes the value instead.
        private static void ConfigureRowVersion(IMutableProperty property)
        {
            if (property.IsConcurrencyToken
                && property.ClrType == typeof(byte[])
                && property.ValueGenerated is ValueGenerated.OnAddOrUpdate)
            {
                property.ValueGenerated = ValueGenerated.Never;
                property.SetColumnType("bytea");
            }
        }

        // [Column] becomes "Column", and a bit compared with 0 or 1 becomes a boolean.
        private static void ConfigureFilter(IMutableEntityType entityType, IMutableIndex index)
        {
            // HasFilter(null) on a unique index makes SQL Server treat two empty values as the same.
            if (index.IsUnique && index.FindAnnotation(RelationalAnnotationNames.Filter) is { Value: null })
            {
                index.SetAreNullsDistinct(false);
            }

            if (index.GetFilter() is not string filter)
            {
                return;
            }

            string[] booleanColumns = entityType.GetProperties()
                .Where(property => (Nullable.GetUnderlyingType(property.ClrType) ?? property.ClrType) == typeof(bool))
                .Select(property => property.GetColumnName())
                .ToArray();

            index.SetFilter(BracketedColumn().Replace(filter, match =>
            {
                string column = match.Groups["column"].Value;
                string bit = match.Groups["bit"].Value;
                string comparison = match.Groups["comparison"].Value;

                return bit.Length > 0 && booleanColumns.Contains(column)
                    ? $"\"{column}\" {comparison} {(bit is "1" ? "true" : "false")}"
                    : $"\"{column}\"{match.Value[(match.Value.IndexOf(']') + 1)..]}";
            }));
        }

        [GeneratedRegex(@"\[(?<column>[^\]]+)\](?:\s*(?<comparison>=|<>|!=)\s*(?<bit>[01])\b)?")]
        private static partial Regex BracketedColumn();
    }
}
