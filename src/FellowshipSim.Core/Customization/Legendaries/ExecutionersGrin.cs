using FellowshipSim.Core.Heroes.Tariq.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class ExecutionersGrin : Legendary
{
    public const int BuffEffectId = 2267;
    public const int MaxStacks = 2;
    public const double FurySpent = 30.0;
    public static readonly ProcKey ProcKey = ProcKey.Of("executioners_grin");

    public static readonly AuraDef Buff = AuraDef.Effect("Executioner's Grin", BuffEffectId, Constants.BuffDuration, MaxStacks) with { IsProc = true };

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<CullingStrike>() is not { } cullingStrike) return;
        cullingStrike.FreeStrike = Buff;
        cullingStrike.FreeStrikeFury = FurySpent;
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (hero.SimContext is not { } ctx) return;
            if (ctx.Outcomes.RollProc(ProcKey, Constants.Chance, ctx)) hero.Auras.Apply(Buff, now);
        };
    }
}
