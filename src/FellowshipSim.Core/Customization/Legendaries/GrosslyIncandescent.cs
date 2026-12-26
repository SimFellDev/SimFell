using FellowshipSim.Core.Heroes.Xavian;
using FellowshipSim.Core.Heroes.Xavian.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class GrosslyIncandescent : Legendary
{
    public const int BuffEffectId = 2723;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Grossly Incandescent", BuffEffectId, maxStacks: t.Of<Tuning>().NumberOfStacks));

    public override void Bind(Hero hero)
    {
        if (hero is not Xavian xavian) return;
        xavian.BrilliantFlash.SwiftReprievalConsumed += ctx =>
        {
            var now = ctx.CurrentTime;
            if (Tuned.NumberOfStacks > 0)
            {
                hero.Auras.Apply(Buff, now);
                if (hero.Auras.GetStacks(Buff, now) < Tuned.NumberOfStacks) return;
                hero.Auras.Remove(Buff, now);
            }
            hero.Auras.Apply(OmegaReprieval.Buff, now);
        };
    }
}
