using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Omniport.PostgreSql;

namespace Omniport.Tests.Unit
{
    public class PostgreSqlStorageBrokerProviderTests
    {
        private sealed class TestEntity
        {
            public int Id { get; set; }
            public DateTimeOffset CreatedAt { get; set; }
        }

        private sealed class TestDbContext : DbContext
        {
            private readonly IStorageBrokerProvider storageBrokerProvider;

            public TestDbContext(IStorageBrokerProvider storageBrokerProvider) =>
                this.storageBrokerProvider = storageBrokerProvider;

            public DbSet<TestEntity> TestEntities => Set<TestEntity>();

            protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
                this.storageBrokerProvider.Configure(optionsBuilder);

            protected override void ConfigureConventions(
                ModelConfigurationBuilder configurationBuilder) =>
                    this.storageBrokerProvider.ConfigureConventions(configurationBuilder);
        }

        [Fact]
        public void ShouldConfigureNpgsqlExtension()
        {
            var provider = new PostgreSqlStorageBrokerProvider(
                connectionString: "Host=localhost;Database=Test;Username=postgres;Password=postgres",
                migrationsAssembly: "Omniport.Tests.Unit");

            var optionsBuilder = new DbContextOptionsBuilder();

            provider.Configure(optionsBuilder);

            bool hasNpgsqlExtension = optionsBuilder.Options.Extensions
                .Any(extension => extension.GetType().Name.Contains("Npgsql"));

            Assert.True(hasNpgsqlExtension);
        }

        [Fact]
        public void ShouldConfigureTimestamptzConventionForDateTimeOffset()
        {
            var provider = new PostgreSqlStorageBrokerProvider(
                connectionString: "Host=localhost;Database=Test;Username=postgres;Password=postgres",
                migrationsAssembly: "Omniport.Tests.Unit");

            using var context = new TestDbContext(provider);

            IEntityType entityType = context.Model.FindEntityType(typeof(TestEntity))!;
            IProperty property = entityType.FindProperty(nameof(TestEntity.CreatedAt))!;

            Assert.Equal("timestamp(6) with time zone", property.GetColumnType());
            Assert.Equal(6, property.GetPrecision());
        }

        [Fact]
        public void ShouldRewriteSqlServerFiltersForPostgreSql()
        {
            var provider = new PostgreSqlStorageBrokerProvider(
                connectionString: "Host=localhost;Database=Test;Username=postgres;Password=postgres",
                migrationsAssembly: "Omniport.Tests.Unit");

            var modelBuilder = new ModelBuilder();

            modelBuilder.Entity<FilteredEntity>(builder =>
            {
                // A ModelBuilder made by hand doesn't discover properties.
                builder.Property(entity => entity.IsLifted);
                builder.HasIndex(entity => entity.Name).HasFilter("[IsLifted] = 0 AND [Status] <> 1");
                builder.HasIndex(entity => entity.Status).HasFilter("[IsLifted]=1 AND [Name] IS NOT NULL");
            });

            provider.ConfigureModel(modelBuilder);

            string?[] filters = modelBuilder.Model.FindEntityType(typeof(FilteredEntity))!
                .GetIndexes()
                .Select(index => index.GetFilter())
                .ToArray();

            Assert.Contains("\"IsLifted\" = false AND \"Status\" <> 1", filters);
            Assert.Contains("\"IsLifted\" = true AND \"Name\" IS NOT NULL", filters);
        }

        private sealed class FilteredEntity
        {
            public int Id { get; set; }
            public string Name { get; set; } = string.Empty;
            public int Status { get; set; }
            public bool IsLifted { get; set; }
        }
    }
}
