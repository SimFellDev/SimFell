namespace FellowshipSim.Engine.Replay;

public static class ModeledAuras
{
    public static HashSet<int> LogIds(Hero hero) => Defs(hero).Keys.ToHashSet();

    public static Dictionary<int, AuraDef> Defs(Hero hero)
    {
        var owners = new List<object> { hero };
        owners.AddRange(hero.Abilities);
        owners.AddRange(hero.Talents);
        owners.AddRange(hero.Gems);
        owners.AddRange(hero.Glyphs);
        if (hero.EquippedWeapon != null) owners.Add(hero.EquippedWeapon);
        owners.AddRange(hero.Augmentations);
        owners.AddRange(hero.Legendaries);
        owners.AddRange(hero.RelicPassives);
        var declared = AuraDef.DeclaredOn(owners.Select(o => o.GetType()));
        var passive = hero.PassiveAuras.Select(a => a.LogId).ToHashSet();
        var defs = new Dictionary<int, AuraDef>();
        foreach (var def in hero.RuntimeAuras.Concat(declared))
        {
            if (def.LogId > 0 && !passive.Contains(def.LogId)) defs.TryAdd(def.LogId, def);
        }
        return defs;
    }
}
