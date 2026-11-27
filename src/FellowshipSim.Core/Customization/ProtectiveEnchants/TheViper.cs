namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

/// <summary>
/// Protective enchant 57: "Your Shields Up causes you to heal for 30% of all damage you deal for 8 seconds" (Helena's
/// description; each hero's names its ability of category Defensive). Its ability 2080 applies the buff of effect 2861 on
/// the cast of the hero's ability of <see cref="AbilityCategory.Defensive"/>. While the buff is up, each of the hero's hits
/// heals the hero for <see cref="DamageHealShare"/> of the hit's damage, a heal of effect <see cref="HealEffectId"/> with no
/// crit and no spread (<see cref="Ability.HealAmount"/>).
/// </summary>
public partial class TheViper : ProtectiveEnchant
{
    /// <summary>The buff on the hero (effect 2861 "The Viper's Strike", applied on the commit of ability 2080).</summary>
    public const int BuffEffectId = 2861;

    /// <summary>The heal's effect (effect 2860 "The Viper's Strike"; log ID 1002860).</summary>
    public const int HealEffectId = 2860;

    /// <summary>
    /// Effect 2861's placeholder: "30% of your damage heals you". Combat logs: the heals' amount + overheal over Helena's
    /// damage inside the buff is 0.2998 in HrNZ6wQfFKGxybDR fight 1 (12,148 heals) and v8rhNxVc3PwDqzBA fight 4 (10,576
    /// heals), and each heal over the hit of its timestamp has the median 0.2999 (v8rhNxVc3PwDqzBA fight 4) and 0.3000
    /// (WcTBrQNX46m9axqP fight 7).
    /// </summary>
    public const double DamageHealShare = 0.3;

    /// <summary>The buff on the hero, for the enchant's 8 seconds (<c>duration</c> of protective enchant 57).</summary>
    public static readonly AuraDef Buff = AuraDef.Effect("The Viper's Strike", BuffEffectId, ProtectiveEnchantDuration);

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero)
    {
        if (hero.PerkRow is not { } row) return;
        var heal = new Heal(hero);
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability.Id == row.TriggerAbilityId) hero.Auras.Apply(Buff, now);
        };
        hero.OnDamageDealt += (in DamageContext hit) =>
        {
            if (hit.Amount <= 0 || hit.SimContext is not { } ctx || !hero.Auras.HasAura(Buff, hit.Timestamp)) return;
            heal.HealAmount(ctx, ctx.HeroMember, DamageHealShare * hit.Amount);
        };
    }

    /// <summary>The heal's source: effect <see cref="HealEffectId"/>'s log ID and name.</summary>
    private sealed class Heal(Hero owner) : Ability(owner, LogIds.Effect(HealEffectId), "The Viper's Strike")
    {
        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
