using System.Buffers.Binary;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Omniport.Extensions;

namespace Omniport.PostgreSql.Conventions
{
    /// <summary>
    /// Translates what a model says in SQL Server's terms. It runs once the model is complete, so a
    /// service cannot configure an entity too late for it.
    /// </summary>
    internal partial class PostgreSqlModelConvention : IModelFinalizingConvention
    {
        private const string TransactionIdColumn = "xmin";
        private const string TransactionIdColumnType = "xid";
        private const string CaseInsensitiveColumnType = "citext";

        private static readonly ValueConverter<byte[], uint> RowVersionConverter =
            new(rowVersion => ToTransactionId(rowVersion),
                transactionId => ToRowVersion(transactionId));

        public void ProcessModelFinalizing(
            IConventionModelBuilder modelBuilder,
            IConventionContext<IConventionModelBuilder> context)
        {
            var model = (IMutableModel)modelBuilder.Metadata;

            foreach (IMutableEntityType entityType in model.GetEntityTypes())
            {
                foreach (IMutableProperty property in entityType.GetDeclaredProperties())
                {
                    ConfigureRowVersion(property);
                    ConfigureCaseInsensitivity(modelBuilder, property);
                }

                foreach (IMutableIndex index in entityType.GetDeclaredIndexes())
                {
                    ConfigureEmptyValues(index);
                    ConfigureFilter(entityType, index);
                }
            }
        }

        // PostgreSQL never fills a bytea column by itself, so a SQL Server style row version would stay null
        // and stale updates would be accepted. xmin is the system column that changes on every update.
        private static void ConfigureRowVersion(IMutableProperty property)
        {
            bool isRowVersion =
                property.ClrType == typeof(byte[])
                && property.IsConcurrencyToken
                && property.ValueGenerated == ValueGenerated.OnAddOrUpdate;

            if (isRowVersion)
            {
                property.SetColumnName(TransactionIdColumn);
                property.SetColumnType(TransactionIdColumnType);
                property.SetValueConverter(RowVersionConverter);
            }
        }

        private static void ConfigureCaseInsensitivity(
            IConventionModelBuilder modelBuilder,
            IMutableProperty property)
        {
            if (property.IsCaseInsensitive())
            {
                modelBuilder.HasPostgresExtension(CaseInsensitiveColumnType);
                property.SetColumnType(CaseInsensitiveColumnType);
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

            if (filter is not null)
            {
                index.SetFilter(TranslateFilter(filter, GetBooleanColumns(entityType)));
            }
        }

        private static HashSet<string> GetBooleanColumns(IMutableEntityType entityType) =>
            entityType.GetProperties()
                .Where(property => Nullable.GetUnderlyingType(property.ClrType) is { } type
                    ? type == typeof(bool)
                    : property.ClrType == typeof(bool))
                .Select(property => property.GetColumnName())
                .ToHashSet();

        private static string TranslateFilter(string filter, HashSet<string> booleanColumns)
        {
            string quotedFilter = BracketedNameOrLiteral().Replace(filter, match =>
                match.Groups["name"].Success
                    ? $"\"{match.Groups["name"].Value}\""
                    : match.Value);

            return BooleanComparison().Replace(quotedFilter, match =>
                booleanColumns.Contains(match.Groups["name"].Value)
                    ? $"{match.Groups["left"].Value}{(match.Groups["bit"].Value == "1" ? "TRUE" : "FALSE")}"
                    : match.Value);
        }

        private static uint ToTransactionId(byte[] rowVersion) =>
            BinaryPrimitives.ReadUInt32BigEndian(rowVersion);

        private static byte[] ToRowVersion(uint transactionId)
        {
            byte[] rowVersion = new byte[sizeof(uint)];
            BinaryPrimitives.WriteUInt32BigEndian(rowVersion, transactionId);

            return rowVersion;
        }

        // A text literal is matched first, so brackets inside it are left alone.
        [GeneratedRegex(@"'(?:[^']|'')*'|\[(?<name>[^\]]+)\]")]
        private static partial Regex BracketedNameOrLiteral();

        [GeneratedRegex(@"(?<left>""(?<name>[^""]+)""\s*(?:=|<>|!=)\s*)(?<bit>[01])\b")]
        private static partial Regex BooleanComparison();
    }
}
