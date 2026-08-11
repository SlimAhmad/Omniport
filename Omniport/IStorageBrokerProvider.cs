using Microsoft.EntityFrameworkCore;

namespace Omniport
{
    public interface IStorageBrokerProvider
    {
        void Configure(DbContextOptionsBuilder optionsBuilder);
        void ConfigureModel(ModelBuilder modelBuilder);
        void ConfigureConventions(ModelConfigurationBuilder configurationBuilder);
    }
}
