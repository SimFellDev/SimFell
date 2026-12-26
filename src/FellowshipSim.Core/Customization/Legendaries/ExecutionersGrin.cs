using FellowshipSim.Core.Heroes.Tariq.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class ExecutionersGrin : Legendary
{
    public const int BuffEffectId = 2267;
    public const int MaxStacks = 2;
    public const double FurySpent = 30.0;
    public static readonly ProcKey ProcKey = ProcKey.Of("executioners_grin");

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Executioner's Grin", BuffEffectId,
        t.Of<Tuning>().BuffDuration, t.Of<Tuning>().MaxStacks) with { IsProc = true });

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<CullingStrike>() is not { } cullingStrike) return;
        cullingStrike.FreeStrike = Buff;
        cullingStrike.FreeStrikeFury = Tuned.FurySpent;
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (hero.SimContext is not { } ctx) return;
            if (ctx.Outcomes.RollProc(ProcKey, Tuned.Chance, ctx) && Tuned.MaxStacks > 0) hero.Auras.Apply(Buff, now);
        };
    }
}
