namespace Omniport.Cosmos
{
    public class CosmosStorageBrokerOptions
    {
        public string ConnectionString { get; set; } = string.Empty;
        public string DatabaseName { get; set; } = string.Empty;
        public string LocalEmulatorEndpoint { get; set; } = "https://localhost:8081";
        public string LocalEmulatorKey { get; set; } =
            "C2y6yDjf5/R+ob0N8A7Cgv30VRDJIWEHLM+4QDU5DE2nQ9nDuVTqobD4b8mGGyPMbIZnqyMsEcaGQy67XIw/Jw==";
        public TargetServerType TargetServerType { get; set; } = TargetServerType.Remote;
    }
}
