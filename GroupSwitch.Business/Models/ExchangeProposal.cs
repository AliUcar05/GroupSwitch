namespace GroupSwitch.Business.Models;

public class ExchangeProposal
{
    public int StudyBlockId { get; set; }
    public List<int> RequestIds { get; set; } = new();
}
