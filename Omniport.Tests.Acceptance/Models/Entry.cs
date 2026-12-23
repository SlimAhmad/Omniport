namespace Omniport.Tests.Acceptance.Models
{
    public class Entry
    {
        public Guid Id { get; set; }
        public Guid AccountId { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}
