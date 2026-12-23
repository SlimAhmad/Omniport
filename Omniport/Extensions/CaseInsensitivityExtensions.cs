using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Omniport.Extensions
{
    public static class CaseInsensitivityExtensions
    {
        private const string CaseInsensitiveAnnotation = "Omniport:CaseInsensitive";

        /// <summary>
        /// Makes comparisons and unique indexes on the column ignore case on every provider. SQL Server's
        /// default collation already does; PostgreSQL stores the column as citext.
        /// </summary>
        public static PropertyBuilder<string> IsCaseInsensitive(this PropertyBuilder<string> propertyBuilder)
        {
            propertyBuilder.HasAnnotation(CaseInsensitiveAnnotation, true);

            return propertyBuilder;
        }

        public static bool IsCaseInsensitive(this IReadOnlyProperty property) =>
            property.FindAnnotation(CaseInsensitiveAnnotation)?.Value is true;
    }
}
