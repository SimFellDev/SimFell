using FellowshipSim.Core.Heroes.Vigour;

namespace FellowshipSim.Core.Customization.Legendaries;

/// <summary>
/// Legendary power 394 (Vigour): "Your Rune of Renewal grants 5% increased maximum health to targets while it is active on
/// them. Your Dawnflare deals 50% more damage and heals all players that have your Rune of Renewal active on them for 50% of
/// the damage dealt by Dawnflare. Additionally, Dawnflare's Cast Time is reduced by 0.1 seconds for 9 seconds each time you
/// cast it, stacking up to a maximum of 0.5 seconds reduction." Effect 2295. UNVERIFIED: no Vigour of the logs has it.
/// </summary>
public partial class ResplendentDawn : Legendary
{
    public const int BuffEffectId = 2295;

    /// <summary>The rune's max health: "5% increased maximum health".</summary>
    public const double RuneMaxHealthMultiplier = 1.05;

    /// <summary>The cast time reduction's stacks: 0.5 s at most, of 0.1 s each.</summary>
    public const int MaxStacks = 5;

    public static readonly AuraDef Buff = AuraDef.Effect("Resplendent Dawn", BuffEffectId, Constants.ReducedCastTimeBuffDuration, MaxStacks);

    public override void Bind(Hero hero)
    {
        if (hero is not Vigour vigour) return;
        vigour.RuneOfRenewal.RuneModifiers.Add(StatModifier.More(StatType.MaxHealth, RuneMaxHealthMultiplier));
        var dawnflare = vigour.Dawnflare;
        dawnflare.DamageMultipliers.Add(_ => Constants.IncreasedDamageDamageMultiplier);
        dawnflare.CastTimeReduction = now => vigour.Auras.GetStacks(Buff, now) * Constants.ReducedCastTimeBuffReducedCastTimeInSeconds;
        dawnflare.Cast += ctx => vigour.Auras.Apply(Buff, ctx.CurrentTime);
        dawnflare.Dealt += (ctx, damage) =>
        {
            double heal = damage * Constants.CastedSingleTargetDamageTalentSingleTargetChargedHotHealAllyDamageToHealFraction;
            if (heal <= 0) return;
            foreach (var member in ctx.Party)
            {
                if (!member.Health.IsDead && vigour.RuneOfRenewal.HasRune(member, ctx.CurrentTime))
                    dawnflare.HealAmount(ctx, member, heal);
            }
        };
    }
}
