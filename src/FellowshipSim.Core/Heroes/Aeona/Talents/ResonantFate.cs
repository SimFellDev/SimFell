namespace FellowshipSim.Core.Heroes.Aeona.Talents;

public partial class ResonantFate : Talent
{
    public const int StacksEffectId = 2584;
    public const int ReductionEffectId = 3259;
    public const int ExhaustedEffectId = 2586;
    public const int StacksToConsume = 100;

    public static readonly AuraDef Stacks = AuraDef.Tuned(t => AuraDef.Effect(TalentName, StacksEffectId, maxStacks: t.Of<Tuning>().StacksToConsume));
    public static readonly AuraDef Reduction = AuraDef.Tuned(t => AuraDef.Effect(TalentName + ": Damage Reduction", ReductionEffectId,
        t.Of<Tuning>().OverhealToDamageReductionDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().OverhealToDamageReductionIncomingDamageMultiplier)));
    public static readonly AuraDef Exhausted = AuraDef.Tuned(t => AuraDef.Effect("Resonant Fate: Exhausted", ExhaustedEffectId, t.Of<Tuning>().TalentCooldown));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        aeona.OnHealingDone += (done, ability, _, ctx) =>
        {
            if (done.Overheal <= 0 || ability is not Abilities.AeonaAbility || !IsRelay(aeona, ability)) return;
            var now = ctx.CurrentTime;
            if (aeona.Auras.HasAura(Exhausted, now)) return;
            var perStack = Tuned.MaxIntellectCoefficient * aeona.PrimaryAttribute(now) / Tuned.StacksToConsume;
            var stacks = (int)Math.Min(Tuned.StacksToConsume, Math.Floor(done.Overheal / perStack));
            if (stacks > 0) aeona.Auras.Apply(Stacks, now, stacks);
        };
        aeona.AmendFate.Amended += (ctx, member, cleansed) =>
        {
            var now = ctx.CurrentTime;
            if (cleansed <= 0 || aeona.Auras.GetStacks(Stacks, now) < Tuned.StacksToConsume) return;
            aeona.Auras.Remove(Stacks, now);
            member.Actor.Auras.Apply(Reduction, now);
            aeona.Auras.Apply(Exhausted, now);
        };
    }

    private static bool IsRelay(Aeona aeona, Ability ability) =>
        ability == aeona.TimeShard || ability == aeona.EchoesOfRuin || ability == aeona.EntropysClaim || ability == aeona.UnfoldingDoom
        || ability == aeona.TemporalBarrage || ability == aeona.Oblivion;
}
