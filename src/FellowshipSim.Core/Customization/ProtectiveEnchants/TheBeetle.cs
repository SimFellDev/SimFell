namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

/// <summary>
/// Protective enchant 52: "When you take damage equal to 40% of your max health or more in a single hit, the damage is
/// reduced by 30%. This can only occur once every 20 seconds." (codex record of protective enchant 52, build 26320967;
/// its granted ability 1951 has no further record). The hit's size is the amount that would reach the hero's health
/// (<see cref="PartyMember.HitReductions"/>, after the absorbs). Each fight's cooldown starts ready.
/// </summary>
public partial class TheBeetle : ProtectiveEnchant
{
    /// <summary>Codex description of protective enchant 52: a hit of 40% of max health or more. UNVERIFIED: the hit's size before or after mitigation.</summary>
    public const double MaxHealthShare = 0.4;

    /// <summary>Codex description of protective enchant 52: the damage is reduced by 30%. UNVERIFIED.</summary>
    public const double DamageReduction = 0.3;

    /// <summary>Codex description of protective enchant 52: once every 20 seconds. UNVERIFIED.</summary>
    public const double CooldownSeconds = 20.0;

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero) => hero.FightBegun += ctx =>
    {
        var readyAt = SimTime.Zero;
        ctx.HeroMember.HitReductions += (member, amount, c) =>
        {
            if (amount < MaxHealthShare * member.Health.Max || c.CurrentTime < readyAt) return 0.0;
            readyAt = c.CurrentTime + SimTime.FromSeconds(CooldownSeconds);
            return amount * DamageReduction;
        };
    };
}
