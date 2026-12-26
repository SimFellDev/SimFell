using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

public partial class ShieldMastery : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero is not Helena helena) return;
        var reduced = new List<Ability>();
        if (hero.GetAbility<ShieldThrow>() is { } shieldThrow) reduced.Add(shieldThrow);
        if (hero.GetAbility<ShieldsUp>() is { } shieldsUp) reduced.Add(shieldsUp);
        helena.HealthLossMitigated += (mitigated, ctx) =>
        {
            var now = ctx.CurrentTime;
            var factor = mitigated / helena.ToughnessMaximum(now) * Tuned.ToughnessTalentBouncyProjectileDefensiveBuffCooldownReductionFactor;
            foreach (var ability in reduced) hero.CooldownOf(ability).Reduce(SimTime.FromSeconds(ability.FullCooldownSeconds(now) * factor), now);
        };
    }
}
