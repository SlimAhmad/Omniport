namespace Omniport.MongoDb
{
    public class MongoDbStorageBrokerOptions
    {
        public string ConnectionString { get; set; } = string.Empty;
        public string DatabaseName { get; set; } = string.Empty;
        public string LocalConnectionString { get; set; } = "mongodb://localhost:27017";
        public TargetServerType TargetServerType { get; set; } = TargetServerType.Remote;
    }
}
