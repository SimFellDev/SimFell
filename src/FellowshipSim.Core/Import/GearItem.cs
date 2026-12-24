namespace FellowshipSim.Core.Import;

public sealed record GearItem(int Id, string Name, GearKind Kind, int ItemLevel, int MaxTempers, int StaminaPerTemper, bool Legendary,
    int WeaponAbilityId, GearStats Stats, int Armor, string[] Dungeons, string Icon)
{
    public const int StatPerTemper = 1;

    public GearStats StatsAt(int tempers)
    {
        var applied = Math.Clamp(tempers, 0, MaxTempers);
        return Stats.Raised(applied * StatPerTemper, applied * StaminaPerTemper);
    }

    public static IReadOnlyList<GearItem> Of(string hero) => GameGearData.Items.GetValueOrDefault(hero) ?? [];

    public static GearItem? Find(string hero, int id) => Of(hero).FirstOrDefault(i => i.Id == id);
}
