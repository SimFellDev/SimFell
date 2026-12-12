using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Core.Heroes.Gunde.Talents;

public partial class AncestralInstinct : Talent
{
    public const int EffectId = 3225;
    public static readonly ProcKey ProcKey = ProcKey.Of("ancestral_instinct");

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, EffectId, TalentDuration,
        modifiers: StatModifier.Add(StatType.PrimaryAttributeMultiplier, Constants.StrengthMultiplier - 1.0)) with { IsProc = true };

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is not (ReaversEdge or GrimCarve) || hero.SimContext is not { } ctx) return;
            if (ctx.Outcomes.RollProc(ProcKey, Constants.ProcChance, ctx)) hero.Auras.Apply(Buff, now);
        };
    }
}
