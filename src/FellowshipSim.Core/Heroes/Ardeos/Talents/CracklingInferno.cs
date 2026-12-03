using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Core.Heroes.Ardeos.Talents;

public partial class CracklingInferno : Talent
{
    public const int EffectId = 2302;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var ardeos = (Ardeos)hero;
        var wave = ardeos.GetAbility<InfernalWave>();
        if (wave == null) return;
        wave.CritChanceBonus += Constants.CastedDotBoostProjectileTalentIncreasedCritChance;
        var burn = new Burn(ardeos);
        wave.Hit += (in DamageContext hit) =>
        {
            if (hit.IsCrit && hit.Amount > 0 && hit.Target != null && hit.SimContext != null)
            {
                ardeos.Dots.Apply(hit.SimContext, burn, hit.Target, pool: hit.Amount * Constants.DamageDoneToDotDamageScaler);
            }
        };
    }

    private sealed class Burn(Ardeos owner)
        : DamageOverTime(owner, EffectId, TalentName, Constants.TickPeriod, Constants.DotDuration, DotStacking.Accumulate);
}
