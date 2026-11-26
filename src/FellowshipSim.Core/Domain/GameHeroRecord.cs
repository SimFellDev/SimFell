namespace FellowshipSim.Core.Domain;

/// <summary>
/// A hero record of the game data: its ID, name, role and main stat, and its base attributes of health, avoidance and
/// threat (game data <c>baseAttributes</c>). <see cref="Import.GameHeroData.Heroes"/> has every hero record, and each hero
/// class has its own in <see cref="Hero.Record"/>.
/// </summary>
public sealed record GameHeroRecord(int Id, string Name, Role Role, MainStat MainStat, double BaseHealth, double StaminaToMaxHealthMultiplier,
    double DodgeChance, double ParryChance, double BlockChance, double DamageThreatMultiplier, double HealThreatMultiplier,
    double IncomingDamageMultiplier)
{
    /// <summary>True for a hero with a parry chance: the tanks and the melee damage dealers.</summary>
    public bool Melee => ParryChance > 0;

    /// <summary>Max health at <paramref name="stamina"/>, before the max health modifiers.</summary>
    public double BaseMaxHealth(double stamina) => BaseHealth + stamina * StaminaToMaxHealthMultiplier;
}
