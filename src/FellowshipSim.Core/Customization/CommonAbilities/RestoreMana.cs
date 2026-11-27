namespace FellowshipSim.Core.Customization.CommonAbilities;

/// <summary>
/// Ability 188 (a relic ability, the Mana Potion charm's relic power 255): restores <see cref="MaxManaFraction"/> of the caster's
/// maximum Mana (effect 159: Mana Additive 0.4 of MaxMana, row <c>RelicPower.ManaPotion.MaxManaFraction</c>; the tooltip's 30%
/// is older). Instant, with no global cooldown ("Can be used during Global Cooldown"), and a 120 s cooldown times the relic
/// cooldown gem factor. Game data (build 26320967). A hero with no Mana cannot cast it. Combat logs: the 50 casts of the 24
/// Vigour slices each raise Mana by 576 of 1440 (data/research/tank-healer/wp15-vigour/scripts/mana.cs).
/// </summary>
public class RestoreMana : RelicPower
{
    public const int AbilityId = 188;
    public const string AbilityName = "Restore Mana";
    public const double CooldownSeconds = 120.0;

    /// <summary>Game data: row <c>RelicPower.ManaPotion.MaxManaFraction</c>.</summary>
    public const double MaxManaFraction = 0.4;

    public RestoreMana(Hero owner) : base(owner, AbilityId, AbilityName, CooldownSeconds)
    {
        IgnoresGcd = true;
        TargetKind = AbilityTargetKind.Hero;
    }

    private ResourceDef? Mana => Owner.FindResource("mana");

    protected override bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        if (Mana == null)
        {
            reason = explain ? $"{Owner.Name} has no Mana" : null;
            return false;
        }
        return base.CanCast(ctx, explain, out reason);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (Mana is { } mana) Owner.GainResource(mana, Owner.Resources.Get(mana).Max * MaxManaFraction, ctx);
    }
}
