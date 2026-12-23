namespace Omniport.Tests.Acceptance.Models
{
    public class Slot
    {
        public Guid Id { get; set; }
        public int Day { get; set; }
        public Guid? TenantId { get; set; }
    }
}
