using Microsoft.EntityFrameworkCore;
using Omniport.Extensions;
using Omniport.Tests.Acceptance.Models;

namespace Omniport.Tests.Acceptance.Brokers
{
    // Configured in SQL Server's terms on purpose, as the services' models are.
    public class AccountStorageBroker : OmniportContext
    {
        public AccountStorageBroker(IStorageBrokerProvider storageBrokerProvider)
            : base(storageBrokerProvider)
        { }

        public DbSet<Account> Accounts => Set<Account>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Account>(builder =>
            {
                builder.Property(account => account.Email).HasMaxLength(200).IsCaseInsensitive();
                builder.Property(account => account.Reference).HasMaxLength(200);
                builder.Property(account => account.Balance).HasColumnType("decimal(18,2)");
                builder.Property(account => account.RowVersion).IsRowVersion();

                builder.HasOne<Account>()
                    .WithMany()
                    .HasForeignKey(account => account.ParentId)
                    .OnDelete(DeleteBehavior.Restrict);

                builder.HasIndex(account => account.Email)
                    .IsUnique()
                    .HasFilter("[IsArchived] = 0");

                builder.HasIndex(account => account.Reference)
                    .IsUnique()
                    .HasFilter("[Reference] IS NOT NULL");

                builder.HasIndex(account => new { account.TenantId, account.BranchId })
                    .IsUnique()
                    .HasFilter(null);

                builder.HasIndex(account => account.OwnerId).IsUnique();
            });
        }
    }
}
