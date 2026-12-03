namespace FellowshipSim.UI.Services;

public sealed record Visitor(string Id, bool OwnsDataFolder)
{
    public static Visitor DataFolderOwner { get; } = new("local", OwnsDataFolder: true);

    public string Key(string path) => OwnsDataFolder ? path : $"visitors/{Id}/{path}";
}
