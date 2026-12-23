using Microsoft.EntityFrameworkCore;

namespace Omniport
{
    // Kept apart from IStorageBrokerProvider so that existing providers stay valid without it.
    public interface IStorageErrorTranslator
    {
        // Returns the matching EFxceptions exception, or the given exception when there is none.
        Exception Translate(DbUpdateException dbUpdateException);
    }
}
