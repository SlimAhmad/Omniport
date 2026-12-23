using System.Data.Common;

namespace Omniport
{
    /// <summary>
    /// Implemented by the relational providers, so that <see cref="OmniportContext"/> can turn any
    /// database's errors into the same EFxceptions. A code is always the SQL Server error number
    /// that EFxceptions understands, whichever database raised the error.
    /// </summary>
    public interface IStorageErrorProvider
    {
        int GetErrorCode(DbException dbException);
    }
}
