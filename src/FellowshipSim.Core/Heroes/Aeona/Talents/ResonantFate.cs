namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 536: "When your Deferred Fate: Relay or Deferred Fate: Mass Relay overheals, you gain stacks of Resonant Fate
/// relative to the amount of overhealing. Once you reach 100 stacks of Resonant Fate, your next Amend Fate that removes Stagger
/// on a player also grants that player 12% Damage Reduction for 15 seconds. Resonant Fate cannot gain stacks for 20 seconds
/// after it has been consumed." Effect 2584 (100 stacks), a stack for each 1% of
/// <c>Constants.MaxIntellectCoefficient</c> × Intellect of relay overhealing; at 100 stacks the next Amend Fate that cleanses
/// gives its member effect 3259 (IncomingDamageMultiplier MultiplyCompound
/// <c>Constants.OverhealToDamageReductionIncomingDamageMultiplier</c>, <c>Constants.OverhealToDamageReductionDuration</c> s), and
/// Aeona effect 2586 for <see cref="TalentCooldown"/> s, when no stack comes. Combat logs (PFtrX9RZJxmv1QfT fight 2): 18
/// applications of 1003259 on members and 19 of 1002586. UNVERIFIED: the overhealing a stack takes.
/// </summary>
public partial class ResonantFate : Talent
{
    public const int StacksEffectId = 2584;
    public const int ReductionEffectId = 3259;
    public const int ExhaustedEffectId = 2586;
    public const int StacksToConsume = 100;

    public static readonly AuraDef Stacks = AuraDef.Effect(TalentName, StacksEffectId, maxStacks: StacksToConsume);
    public static readonly AuraDef Reduction = AuraDef.Effect(TalentName + ": Damage Reduction", ReductionEffectId,
        Constants.OverhealToDamageReductionDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, Constants.OverhealToDamageReductionIncomingDamageMultiplier));
    public static readonly AuraDef Exhausted = AuraDef.Effect("Resonant Fate: Exhausted", ExhaustedEffectId, TalentCooldown);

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
            double perStack = Constants.MaxIntellectCoefficient * aeona.PrimaryAttribute(now) / StacksToConsume;
            int stacks = (int)Math.Floor(done.Overheal / perStack);
            if (stacks > 0) aeona.Auras.Apply(Stacks, now, stacks);
        };
        aeona.AmendFate.Amended += (ctx, member, cleansed) =>
        {
            var now = ctx.CurrentTime;
            if (cleansed <= 0 || aeona.Auras.GetStacks(Stacks, now) < StacksToConsume) return;
            aeona.Auras.Remove(Stacks, now);
            member.Actor.Auras.Apply(Reduction, now);
            aeona.Auras.Apply(Exhausted, now);
        };
    }

    private static bool IsRelay(Aeona aeona, Ability ability) =>
        ability == aeona.TimeShard || ability == aeona.EchoesOfRuin || ability == aeona.EntropysClaim || ability == aeona.UnfoldingDoom
        || ability == aeona.TemporalBarrage || ability == aeona.Oblivion;
}
