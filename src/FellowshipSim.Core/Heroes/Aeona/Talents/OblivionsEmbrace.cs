namespace FellowshipSim.Core.Heroes.Aeona.Talents;

public partial class OblivionsEmbrace : Talent
{
    public const int AbsorbEffectId = 2736;

    public double MaxAbsorb(Hero aeona, PartyMember member, SimTime now) =>
        Tuned.MaxHealthBasedAbsorbLimit * member.Health.Max * (1.0 + aeona.Expertise(now));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        var oblivion = aeona.Oblivion;
        oblivion.CritPowerMultiplier *= Tuned.CritPowerBonusAdditiveMultiplier;
        aeona.OnHealingDone += (done, ability, member, ctx) =>
        {
            if (ability != oblivion || done.Overheal <= 0) return;
            var now = ctx.CurrentTime;
            var left = 0.0;
            foreach (var absorb in member.Absorbs)
            {
                if (absorb.EffectId == AbsorbEffectId && ReferenceEquals(absorb.Caster, aeona) && absorb.IsActive(now)) left += absorb.Amount;
            }
            var amount = Math.Min(left + done.Overheal * Tuned.OverhealToAbsorbMultiplier, MaxAbsorb(aeona, member, now));
            ctx.ApplyAbsorb(member, aeona, AbsorbEffectId, amount, Tuned.TalentDuration, Tuned.AbsorbConsumptionScaler, oblivion);
        };
    }
}
