namespace Omniport.Exceptions
{
    public class InvalidStorageBackendException : Exception
    {
        public InvalidStorageBackendException(string message)
            : base(message)
        { }
    }
}
