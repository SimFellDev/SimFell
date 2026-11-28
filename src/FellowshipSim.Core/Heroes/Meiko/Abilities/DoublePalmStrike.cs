namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

/// <summary>
/// Ability 1105, a Palm Technique finisher (Spirit Palm then Wind Kick): "Strike target enemy with both palms, dealing
/// 1253.2% of Agility damage. Grants Spirited Strikes for 30 seconds. SPIRITED STRIKES: +25% Magic Damage Reduction, +5%
/// Parry. Can be used during Global Cooldown". Logged under 1105.
/// </summary>
public class DoublePalmStrike : MeikoFinisher
{
    public const int AbilityId = 1105;
    public const string AbilityName = "Double Palm Strike";
    /// <summary>Placeholder DoublePalmDmg: 1253.2% of Agility.</summary>
    public const double Coefficient = 12.532;

    /// <summary>Effect 1534: Spirited Strikes on Meiko.</summary>
    public const int BuffEffectId = 1534;
    /// <summary>Row <c>Meiko.MeleeDamageImmediateSelfBuff.Buff.IncomingMagicDamageMultiplier</c> 0.75 (MultiplyCompound).</summary>
    public const double MagicDamageTaken = 0.75;
    /// <summary>Row <c>Meiko.MeleeDamageImmediateSelfBuff.Buff.ParryChanceIncrease</c> 0.05 (Additive).</summary>
    public const double ParryChanceIncrease = 0.05;
    /// <summary>Row <c>Meiko.MeleeDamageImmediateSelfBuff.Buff.Duration</c> 30.</summary>
    public const double BuffSeconds = 30;

    /// <summary>
    /// Spirited Strikes (effect 1534): MagicalIncomingDamageMultiplier × 0.75 and ParryChance + 0.05 for 30 s (game data rows
    /// above; the tooltip's 25% matches the row). Combat logs (7Zmfx9gq6HjvThzc fight 2): 14 applications and 7 refreshes of
    /// 1001534 of 30 s from ability 1105.
    /// </summary>
    public static readonly AuraDef Buff = AuraDef.Effect("Spirited Strikes", BuffEffectId, BuffSeconds,
        modifiers: [StatModifier.More(StatType.MagicalIncomingDamageMultiplier, MagicDamageTaken), StatModifier.Add(StatType.ParryChance, ParryChanceIncrease)]);

    /// <summary>A Double Palm Strike struck its enemy (Forbidden Technique).</summary>
    public event Action<SimulationContext, EnemyTarget>? Struck;

    public DoublePalmStrike(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory.Core, Technique.Palm, Technique.Kick)
    {
        TargetedOffensive = true;
        BaseCoefficient = Coefficient;
    }

    protected override void Strike(SimulationContext ctx, EnemyTarget target)
    {
        DealDamage(ctx, target);
        Owner.Auras.Apply(Buff, ctx.CurrentTime);
        Struck?.Invoke(ctx, target);
    }
}
