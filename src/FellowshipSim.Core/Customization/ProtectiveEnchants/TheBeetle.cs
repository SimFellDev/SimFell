namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public partial class TheBeetle : ProtectiveEnchant
{
    public const double MaxHealthShare = 0.4;

    public const double DamageReduction = 0.25;

    public const double CooldownSeconds = 20.0;

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero) => hero.FightBegun += ctx =>
    {
        var readyAt = SimTime.Zero;
        ctx.HeroMember.HitReductions += (member, amount, c) =>
        {
            if (amount <= Tuned.MaxHealthShare * member.Health.Max || c.CurrentTime < readyAt) return 0.0;
            readyAt = c.CurrentTime + SimTime.FromSeconds(Tuned.CooldownSeconds);
            return amount * Tuned.DamageReduction;
        };
    };
}
