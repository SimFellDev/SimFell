namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

/// <summary>
/// Protective enchant 53: "When you take damage that would kill you, your health is set to 1 and you are Immune to damage
/// for 3 seconds. This effect can only happen once every 480 seconds." (codex record of protective enchant 53, build
/// 26320967). Its granted ability 1950 scales off Damage Mitigation Scale, so the immunity is a
/// <see cref="StatType.DamageMitigationScale"/> of 0. <see cref="PartyMember.BeforeDeath"/> keeps the hero at 1 health. Each
/// fight's cooldown starts ready. UNVERIFIED: the durations and the immunity's attribute.
/// </summary>
public partial class TheMountain : ProtectiveEnchant
{
    /// <summary>Codex description of protective enchant 53: Immune to damage for 3 seconds. UNVERIFIED.</summary>
    public const double ImmuneSeconds = 3.0;

    /// <summary>Codex description of protective enchant 53: once every 480 seconds. UNVERIFIED.</summary>
    public const double CooldownSeconds = 480.0;

    /// <summary>The immunity: the effect's ID is not in the codex, so it has no log ID. UNVERIFIED: the attribute (ability 1950's <c>scalesOff</c>).</summary>
    public static readonly AuraDef Immunity = AuraDef.Internal("The Mountain: Immune", ImmuneSeconds, 1,
        StatModifier.More(StatType.DamageMitigationScale, 0.0));

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero) => hero.FightBegun += ctx =>
    {
        var readyAt = SimTime.Zero;
        ctx.HeroMember.BeforeDeath += (member, c) =>
        {
            if (c.CurrentTime < readyAt) return false;
            readyAt = c.CurrentTime + SimTime.FromSeconds(CooldownSeconds);
            member.Actor.Auras.Apply(Immunity, c.CurrentTime);
            return true;
        };
    };
}
