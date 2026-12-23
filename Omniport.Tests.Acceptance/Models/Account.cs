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
        public DateTimeOffset CreatedDate { get; set; }
        public byte[]? RowVersion { get; set; }
    }
}
