namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public partial class TheMountain : ProtectiveEnchant
{
    public const double ImmuneSeconds = 3.0;

    public const double CooldownSeconds = 480.0;

    public const double ImmunityDamageMultiplier = 0.0;

    public static readonly AuraDef Immunity = AuraDef.Tuned(t => AuraDef.Internal("The Mountain: Immune", t.Of<Tuning>().ImmuneSeconds, 1,
        StatModifier.More(StatType.DamageMitigationScale, t.Of<Tuning>().ImmunityDamageMultiplier)));

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero) => hero.FightBegun += ctx =>
    {
        var readyAt = SimTime.Zero;
        ctx.HeroMember.BeforeDeath += (member, c) =>
        {
            if (c.CurrentTime < readyAt) return false;
            readyAt = c.CurrentTime + SimTime.FromSeconds(Tuned.CooldownSeconds);
            member.Actor.Auras.Apply(Immunity, c.CurrentTime);
            return true;
        };
    };
}
