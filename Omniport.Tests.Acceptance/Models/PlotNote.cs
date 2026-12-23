namespace Omniport.Tests.Acceptance.Models
{
    public class PlotNote
    {
        public Guid Id { get; set; }
        public Guid PlotId { get; set; }
        public Plot? Plot { get; set; }
    }
}
