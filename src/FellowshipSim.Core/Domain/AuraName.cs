namespace FellowshipSim.Core.Domain;

public sealed class AuraName
{
    private readonly Lock _gate = new();
    private AuraId[] _ids = [];

    internal AuraName(string slug) => Slug = slug;

    public string Slug { get; }

    internal ReadOnlySpan<AuraId> Ids => Volatile.Read(ref _ids);

    public static AuraName Of(string slug) => AuraSlots.NameOf(slug);

    internal bool Names(Aura aura) => ReferenceEquals(aura.Def.AplName, this);

    internal void Include(AuraId id)
    {
        if (Ids.Contains(id)) return;
        lock (_gate)
        {
            var ids = _ids;
            if (ids.AsSpan().Contains(id)) return;
            Volatile.Write(ref _ids, [.. ids, id]);
        }
    }

    public override string ToString() => Slug;
}
