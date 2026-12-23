using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Omniport.Extensions;
using Omniport.PostgreSql;
using Omniport.SqlServer;

namespace Omniport.Tests.Unit
{
    public class PostgreSqlModelConventionTests
    {
        private sealed class TestEntity
        {
            public int Id { get; set; }
            public string Name { get; set; } = string.Empty;
            public bool IsReplay { get; set; }
            public int Status { get; set; }
            public byte[]? Content { get; set; }
            public byte[]? RowVersion { get; set; }
        }

        // EF Core caches one model per context type, so each provider needs its own.
        private sealed class PostgreSqlTestContext() : TestContext(new PostgreSqlStorageBrokerProvider(
            connectionString: "Host=localhost",
            migrationsAssembly: "Omniport.Tests.Unit"));

        private sealed class SqlServerTestContext() : TestContext(new SqlServerStorageBrokerProvider(
            connectionString: "Server=localhost",
            migrationsAssembly: "Omniport.Tests.Unit"));

        private abstract class TestContext(IStorageBrokerProvider storageBrokerProvider)
            : OmniportContext(storageBrokerProvider)
        {
            protected override void OnModelCreating(ModelBuilder modelBuilder)
            {
                modelBuilder.Entity<TestEntity>(builder =>
                {
                    builder.Property(entity => entity.Name).IsCaseInsensitive();
                    builder.Property(entity => entity.RowVersion).IsRowVersion();

                    builder.HasIndex(entity => entity.Name, "NotReplayed")
                        .HasFilter("[IsReplay] = 0 AND [Name] <> '[none]'");

                    builder.HasIndex(entity => entity.Name, "Replayed")
                        .HasFilter("[IsReplay] = 1 AND [Status] = 1");

                    builder.HasIndex(entity => entity.Name, "Excluded")
                        .HasFilter("[IsReplay] != 1");

                    builder.HasIndex(entity => entity.Status, "EmptyValuesEqual")
                        .IsUnique()
                        .HasFilter(null);

                    builder.HasIndex(entity => entity.Status, "LeftToDefault")
                        .IsUnique();
                });
            }
        }

        [Fact]
        public void ShouldMapRowVersionToTransactionId()
        {
            IEntityType entityType = GetEntityType(new PostgreSqlTestContext());
            IProperty rowVersion = entityType.FindProperty(nameof(TestEntity.RowVersion))!;
            IProperty content = entityType.FindProperty(nameof(TestEntity.Content))!;

            Assert.Equal("xmin", rowVersion.GetColumnName());
            Assert.Equal("xid", rowVersion.GetColumnType());
            Assert.True(rowVersion.IsConcurrencyToken);
            Assert.Equal("bytea", content.GetColumnType());
        }

        [Theory]
        [InlineData("NotReplayed", "\"IsReplay\" = FALSE AND \"Name\" <> '[none]'")]
        [InlineData("Replayed", "\"IsReplay\" = TRUE AND \"Status\" = 1")]
        [InlineData("Excluded", "\"IsReplay\" != TRUE")]
        public void ShouldTranslateIndexFilter(string indexName, string expectedFilter)
        {
            IEntityType entityType = GetEntityType(new PostgreSqlTestContext());

            Assert.Equal(expectedFilter, entityType.FindIndex(indexName)!.GetFilter());
        }

        [Theory]
        [InlineData("EmptyValuesEqual", false)]
        [InlineData("LeftToDefault", true)]
        public void ShouldTreatEmptyValuesAsEqualOnlyIfFilterIsRemoved(
            string indexName,
            bool expectedNullsDistinct)
        {
            // The option is only kept in the design-time model, which migrations are made from.
            using var context = new PostgreSqlTestContext();
            IModel model = context.GetService<IDesignTimeModel>().Model;
            IEntityType entityType = model.FindEntityType(typeof(TestEntity))!;

            Assert.Equal(
                expectedNullsDistinct,
                entityType.FindIndex(indexName)!.GetAreNullsDistinct() ?? true);
        }

        [Fact]
        public void ShouldMapCaseInsensitiveTextToCitext()
        {
            IEntityType entityType = GetEntityType(new PostgreSqlTestContext());

            Assert.Equal("citext", entityType.FindProperty(nameof(TestEntity.Name))!.GetColumnType());
        }

        [Fact]
        public void ShouldLeaveSqlServerModelAsConfigured()
        {
            IEntityType entityType = GetEntityType(new SqlServerTestContext());

            Assert.Equal("rowversion", entityType.FindProperty(nameof(TestEntity.RowVersion))!.GetColumnType());
            Assert.Equal("nvarchar(450)", entityType.FindProperty(nameof(TestEntity.Name))!.GetColumnType());

            Assert.Equal(
                "[IsReplay] = 0 AND [Name] <> '[none]'",
                entityType.FindIndex("NotReplayed")!.GetFilter());
        }

        private static IEntityType GetEntityType(DbContext context)
        {
            using (context)
            {
                return context.Model.FindEntityType(typeof(TestEntity))!;
            }
        }
    }
}
