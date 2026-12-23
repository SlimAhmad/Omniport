using Microsoft.EntityFrameworkCore;

namespace Omniport
{
    public abstract class OmniportContext : DbContext
    {
        private readonly IStorageBrokerProvider storageBrokerProvider;

        protected OmniportContext(IStorageBrokerProvider storageBrokerProvider) =>
            this.storageBrokerProvider = storageBrokerProvider;
    }
}
