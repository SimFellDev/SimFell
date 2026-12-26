namespace FellowshipSim.Core.Import;

public sealed record UnreadItem(int ItemId, string Name, int ItemLevel, int Quality, int Tempers)
{
    public string Describe() => $"{Name} (item {ItemId}) at item level {ItemLevel}, quality {Quality} and {Tempers} tempers";
}
