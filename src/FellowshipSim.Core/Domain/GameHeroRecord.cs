namespace FellowshipSim.Core.Domain;

public sealed record GameHeroRecord(int Id, string Name, Role Role, MainStat MainStat, double BaseHealth, double StaminaToMaxHealthMultiplier,
    double DodgeChance, double ParryChance, double BlockChance, double DamageThreatMultiplier, double HealThreatMultiplier,
    double IncomingDamageMultiplier)
{
    public bool Melee => ParryChance > 0;

    public double BaseMaxHealth(double stamina) => BaseHealth + stamina * StaminaToMaxHealthMultiplier;
}
