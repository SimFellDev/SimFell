namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

/// <summary>
/// Protective enchant 61: "Your Shields Up grants you an absorb equal to 6% of your maximum health that lasts for up to 12
/// seconds. Damage dealt to the shield is reduced by 50%." (Helena's description; each hero's names its own ability.) Its
/// ability 2074 (<c>GA_Perk_Passive_MaxHealthBasedAbsorb</c>, ubergraph offset 997) waits for the commit of the ability of its
/// hero's row (<see cref="Hero.PerkRow"/>; Helena's: Shields Up, tag <c>CustomAssetTags.Warmaster.DefenceBuff.Ability</c>); a
/// hero with no row read has no trigger. Each commit applies effect 2854 with the row's share of max health then, no
/// Expertise term (<c>UseAbsorptionMultipliers</c> false), replacing the absorb before (offset 49).
/// </summary>
public partial class TheDragon : ProtectiveEnchant
{
    /// <summary>The absorb's effect (effect 2854 "The Dragon's Embrace").</summary>
    public const int AbsorbEffectId = 2854;

    /// <summary>The enchant's ability (ability 2074 "The Dragon's Embrace"), the absorb's source.</summary>
    public const int AbilityId = 2074;

    /// <summary>Row <c>Perk.MaxHealthBasedAbsorb.ConsumptionScaler</c> 0.5 (effect 2854's <c>AbsorbConsumptionScaler</c>).</summary>
    public const double ConsumptionScaler = 0.5;

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero)
    {
        if (hero.PerkRow is not { } row) return;
        var source = new Embrace(hero);
        hero.OnCastCompleted += (ability, _, _) =>
        {
            if (ability.Id != row.TriggerAbilityId || hero.SimContext is not { } ctx) return;
            var member = ctx.HeroMember;
            ctx.ApplyAbsorb(member, hero, AbsorbEffectId, row.DragonMaxHealthShare * member.Health.Max, ProtectiveEnchantDuration, ConsumptionScaler, source);
        };
    }

    /// <summary>The absorb's source: ability 2074.</summary>
    private sealed class Embrace(Hero owner) : Ability(owner, AbilityId, "The Dragon's Embrace")
    {
        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
