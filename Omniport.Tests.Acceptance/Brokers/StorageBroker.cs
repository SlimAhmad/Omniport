using EFxceptions;
using Microsoft.EntityFrameworkCore;
using Omniport.Tests.Acceptance.Models;

namespace Omniport.Tests.Acceptance.Brokers
{
    // Written the way a microservice writes its own, with SQL Server's filters and row version.
    public class StorageBroker : EFxceptionsContext
    {
        private readonly IStorageBrokerProvider storageBrokerProvider;

        public StorageBroker(IStorageBrokerProvider storageBrokerProvider) =>
            this.storageBrokerProvider = storageBrokerProvider;

        public DbSet<Account> Accounts => Set<Account>();
        public DbSet<Entry> Entries => Set<Entry>();
        public DbSet<Slot> Slots => Set<Slot>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
            this.storageBrokerProvider.Configure(optionsBuilder);
        }

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
            this.storageBrokerProvider.ConfigureConventions(configurationBuilder);

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Account>(builder =>
            {
                builder.Property(account => account.Email).HasMaxLength(100);
                builder.Property(account => account.Reference).HasMaxLength(100);
                builder.Property(account => account.Balance).HasPrecision(18, 2);
                builder.Property(account => account.RowVersion).IsRowVersion();

                builder.HasIndex(account => account.Email)
                    .IsUnique()
                    .HasFilter("[IsClosed] = 0");

                builder.HasIndex(account => account.Reference)
                    .IsUnique()
                    .HasFilter("[Reference] IS NOT NULL AND [Balance] <> 1");
            });

            modelBuilder.Entity<Entry>(builder =>
            {
                builder.Property(entry => entry.Name).HasMaxLength(10);

                builder.HasOne<Account>()
                    .WithMany()
                    .HasForeignKey(entry => entry.AccountId);
            });

            modelBuilder.Entity<Slot>()
                .HasIndex(slot => new { slot.Day, slot.TenantId })
                .IsUnique()
                .HasFilter(null);

            this.storageBrokerProvider.ConfigureModel(modelBuilder);
        }
    }
}
