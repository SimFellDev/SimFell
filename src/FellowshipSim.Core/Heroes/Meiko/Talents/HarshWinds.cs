using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

/// <summary>
/// Talent 98: "Your Spirited Vortex deals 20% more damage. Each time you perform a finisher ability while Spirited Vortex is
/// active it grants you +20% dodge chance, stacking up to 3 times. All stacks of the bonus dodge are consumed upon
/// successfully dodging an attack" (Meiko.DurationalAoeDamageBuff.Talent.IncreasedDamage.DamageMultiplier 1.2 on ability
/// 1120 and effect 1569). The dodge is effect 2454: DodgeChance + <see cref="Constants.FinisherIncreasedDodgeChanceAdditionalDodgeChance"/>
/// (Additive) a stack, <see cref="MaxStacks"/> stacks, <see cref="BuffSeconds"/> s, every stack removed at a dodge (game data:
/// <c>..._FinisherIncreasedDodgeChance_Manager</c> 552 to 766). UNVERIFIED: one combat log has the talent
/// (PrW4639VM7hYFD2g fight 13).
/// </summary>
public partial class HarshWinds : Talent
{
    public const int BuffEffectId = 2454;
    public const int MaxStacks = 3;
    public const double BuffSeconds = 12;

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId, BuffSeconds, MaxStacks,
        StatModifier.Add(StatType.DodgeChance, Constants.FinisherIncreasedDodgeChanceAdditionalDodgeChance));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.GetAbility<SpiritedVortex>()?.AddDamageMultiplier(Constants.DurationalAoeDamageBuffTalentIncreasedDamageDamageMultiplier);
        if (hero is not Meiko meiko) return;
        meiko.Finished += (ctx, _, _) =>
        {
            if (hero.Auras.HasAura(SpiritedVortex.Buff, ctx.CurrentTime)) hero.Auras.Apply(Buff, ctx.CurrentTime);
        };
        hero.OnDamageTaken += (taken, _, ctx) =>
        {
            if (taken.Outcome == IncomingHitOutcome.Dodge) hero.Auras.Remove(Buff, ctx.CurrentTime);
        };
    }
}
