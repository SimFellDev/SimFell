using FellowshipSim.Core.Heroes.Vigour;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class ResplendentDawn : Legendary
{
    public const int BuffEffectId = 2295;

    public const double RuneMaxHealthMultiplier = 1.05;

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
