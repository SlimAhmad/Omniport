namespace Omniport.Tests.Acceptance.Models
{
    public class Plot
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string OwnerEmail { get; set; } = string.Empty;
        public string? ShareToken { get; set; }
        public bool IsMain { get; set; }
        public Guid TenantId { get; set; }
        public Guid? EstateId { get; set; }
        public Guid? OwnerId { get; set; }
        public DateTimeOffset UpdatedDate { get; set; }
        public byte[]? RowVersion { get; set; }
        public List<PlotNote> Notes { get; set; } = [];
    }
}
