using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Core.Heroes.Gunde.Talents;

public partial class Bloodbath : Talent
{
    public const int EffectId = 3216;

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, EffectId, Constants.CooldownAccelerationDuration) with { KeepsOnDeath = true };

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is GrimCarve) hero.Auras.Apply(Buff, now);
        };
        hero.CooldownAccelerations.Add((ability, now) => ability is ReignInBlood && hero.Auras.HasAura(Buff, now) ? Constants.TargetedAoeProjectileTalentCooldownAccelerationAdditionalCooldownRecovery : 0.0);
        hero.CooldownAccelerationAuraKeys.Add(Buff.Key);
    }
}
