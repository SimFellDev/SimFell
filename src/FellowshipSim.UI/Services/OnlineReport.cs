namespace FellowshipSim.UI.Services;

public sealed record OnlineReport(string Id, DateTime SavedAt, bool Favorite, string Title, SavedSimSummary Summary)
{
    public SavedSimSummary ToSummary() => Summary with { Id = Id, Title = Title, Favorite = Favorite };
}
