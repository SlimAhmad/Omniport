using Microsoft.EntityFrameworkCore;
using Omniport.Extensions;
using Omniport.Tests.Acceptance.Models;

namespace Omniport.Tests.Acceptance.Brokers
{
    // A consuming service's broker, written once with SQL Server's own filter syntax.
    public class StorageBroker : OmniportContext
    {
        public StorageBroker(IStorageBrokerProvider storageBrokerProvider)
            : base(storageBrokerProvider)
        { }

        public DbSet<Plot> Plots => Set<Plot>();
        public DbSet<PlotNote> PlotNotes => Set<PlotNote>();

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        {
            optionsBuilder.UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
            base.OnConfiguring(optionsBuilder);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Plot>(builder =>
            {
                builder.Property(plot => plot.Id).ValueGeneratedNever();
                builder.Property(plot => plot.RowVersion).IsRowVersion();
                builder.Property(plot => plot.OwnerEmail).HasMaxLength(200).IsCaseInsensitive();
                builder.HasIndex(plot => plot.Name).IsUnique();
                builder.HasIndex(plot => plot.OwnerEmail).IsUnique();

                builder.HasIndex(plot => plot.ShareToken)
                    .IsUnique()
                    .HasFilter("[ShareToken] IS NOT NULL");

                builder.HasIndex(plot => plot.TenantId)
                    .IsUnique()
                    .HasFilter("[IsMain] = 1");

                builder.HasIndex(plot => new { plot.TenantId, plot.EstateId })
                    .IsUnique()
                    .HasFilter(null);

                builder.HasIndex(plot => plot.OwnerId).IsUnique();
            });

            modelBuilder.Entity<PlotNote>()
                .Property(plotNote => plotNote.Id)
                .ValueGeneratedNever();

            this.StorageBrokerProvider.ConfigureModel(modelBuilder);
        }

        public async ValueTask<Plot> InsertPlotAsync(Plot plot)
        {
            this.Entry(plot).State = EntityState.Added;

            return await SaveAndDetachAsync(plot);
        }

        public async ValueTask<Plot> UpdatePlotAsync(Plot plot)
        {
            this.Entry(plot).State = EntityState.Modified;

            return await SaveAndDetachAsync(plot);
        }

        public async ValueTask<Plot> SelectPlotByIdAsync(Guid plotId) =>
            await this.Plots.SingleAsync(plot => plot.Id == plotId);

        private async ValueTask<Plot> SaveAndDetachAsync(Plot plot)
        {
            try
            {
                await SaveChangesAsync();
            }
            finally
            {
                this.Entry(plot).State = EntityState.Detached;
            }

            return plot;
        }
    }
}
