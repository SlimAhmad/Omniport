using Microsoft.EntityFrameworkCore;

namespace Omniport
{
    // Kept apart from IStorageBrokerProvider so that existing providers stay valid without it.
    public interface IStorageErrorTranslator
    {
        Exception Translate(DbUpdateException dbUpdateException);
    }
}
