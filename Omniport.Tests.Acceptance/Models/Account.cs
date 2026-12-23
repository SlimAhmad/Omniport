namespace Omniport.Tests.Acceptance.Models
{
    public class Account
    {
        public Guid Id { get; set; }
        public string Email { get; set; } = string.Empty;
        public string? Reference { get; set; }
        public bool IsArchived { get; set; }
        public decimal Balance { get; set; }
        public Guid? ParentId { get; set; }
        public Guid TenantId { get; set; }
        public Guid? BranchId { get; set; }
        public Guid? OwnerId { get; set; }
        public DateTime VerifiedDate { get; set; }
        public DateTimeOffset CreatedDate { get; set; }
        public byte[]? RowVersion { get; set; }
    }
}
