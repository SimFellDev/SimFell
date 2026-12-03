namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public partial class TheMountain : ProtectiveEnchant
{
    public const double ImmuneSeconds = 3.0;

    public const double CooldownSeconds = 480.0;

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
