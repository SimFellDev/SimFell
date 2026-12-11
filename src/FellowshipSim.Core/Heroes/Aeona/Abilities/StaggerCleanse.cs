namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public static class StaggerCleanse
{
    public static double Cleanse(SimulationContext ctx, Aeona aeona, AeonaAbility ability, PartyMember member, double coefficient,
        double spreadMin, double spreadMax, double manaFactor, double healMultiplier)
    {
        if (member.Health.IsDead) return 0.0;
        var now = ctx.CurrentTime;
        double spread = spreadMin + (spreadMax - spreadMin) * ctx.PartyRng.NextDouble();
        double most = coefficient * aeona.PrimaryAttribute(now) * (1.0 + aeona.Expertise(now)) * spread;
        double cleansed = aeona.DeferredFate.Cleanse(member, most);
        if (cleansed <= 0) return 0.0;
        ctx.ApplyHeal(aeona, ability, member, cleansed * healMultiplier * aeona.AbilityHealMultiplier(ability, now), canCrit: true, aeona.CritChance(now), aeona.CritMultiplier(now), 0.0);
        aeona.GainMana(ctx, manaFactor * Aeona.Mana.Max * cleansed / member.Health.Max);
        aeona.RaiseStaggerCleansed(ctx, ability, member, cleansed);
        return cleansed;
    }
}
