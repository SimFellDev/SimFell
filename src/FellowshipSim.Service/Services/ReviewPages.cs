using FellowshipSim.UI.Services;

namespace FellowshipSim.Service.Services;

public sealed class ReviewPages : IReviewPages
{
    public string Url(string htmlFile) => $"reviews/{Uri.EscapeDataString(htmlFile)}";
}
