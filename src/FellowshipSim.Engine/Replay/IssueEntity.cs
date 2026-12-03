namespace FellowshipSim.Engine.Replay;

public sealed record IssueEntity(IssueEntityKind Kind, int Id, string Name)
{
    public static IssueEntity Damage(int logId, string name) => new(IssueEntityKind.DamageId, logId, name);
    public static IssueEntity Resource(string name) => new(IssueEntityKind.Resource, 0, name);
    public static IssueEntity Aura(int logId, string name) => new(IssueEntityKind.Aura, logId, name);
    public static IssueEntity Ability(string name) => new(IssueEntityKind.Ability, 0, name);
    public static IssueEntity Proc(string key) => new(IssueEntityKind.Proc, 0, key);

    public (IssueEntityKind Kind, int Id, string Name) Key => (Kind, Id, Id != 0 ? "" : Name);

    public string KeyText => $"{Kind}:{(Id != 0 ? Id.ToString(System.Globalization.CultureInfo.InvariantCulture) : Name)}";
}
