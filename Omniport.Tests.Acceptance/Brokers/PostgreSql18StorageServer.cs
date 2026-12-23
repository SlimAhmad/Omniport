namespace Omniport.Tests.Acceptance.Brokers
{
    public class PostgreSql18StorageServer : PostgreSqlStorageServer
    {
        public PostgreSql18StorageServer()
            : base("postgres:18")
        { }
    }
}
