using System.Data.Common;
using EFxceptions.Brokers.DbErrors;
using EFxceptions.Core;
using EFxceptions.Services;
using Microsoft.EntityFrameworkCore;
using Omniport.Brokers.StorageErrors;
using Omniport.Services.StorageErrors;

namespace Omniport
{
    /// <summary>
    /// The base for a StorageBroker that can run on any Omniport relational provider. It throws the
    /// same EFxceptions as EFxceptionsContext does, on SQL Server and on PostgreSQL.
    /// </summary>
    public abstract class OmniportContext : DbContextBase<DbException>
    {
        protected OmniportContext(IStorageBrokerProvider storageBrokerProvider) =>
            this.StorageBrokerProvider = storageBrokerProvider;

        protected IStorageBrokerProvider StorageBrokerProvider { get; }

        // The base constructor calls these two before StorageBrokerProvider is set, so it is read on use.
        protected override IDbErrorBroker<DbException> CreateErrorBroker() =>
            new StorageErrorBroker(() => this.StorageBrokerProvider);

        protected override IEFxceptionService CreateEFxceptionService(
            IDbErrorBroker<DbException> errorBroker) =>
                new StorageErrorService(errorBroker);

        protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder) =>
            this.StorageBrokerProvider.Configure(optionsBuilder);

        protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder) =>
            this.StorageBrokerProvider.ConfigureConventions(configurationBuilder);
    }
}
