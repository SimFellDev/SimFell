using FellowshipSim.Core.Heroes.Rime;
using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class UndulatingSpirit : Legendary
{
    public const int BuffEffectId = 2171;
    public const int StacksGranted = 2;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Undulating Spirit", BuffEffectId, maxStacks: t.Of<Tuning>().StacksGranted));

    public override void Bind(Hero hero)
    {
        if (hero is not Rime rime) return;
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is WintersBlessing && Tuned.StacksGranted > 0) rime.Auras.Apply(Buff, now, setStacks: Tuned.StacksGranted);
        };
        hero.GuaranteedSpiritRefunds.Add(now =>
        {
            if (!hero.Auras.HasAura(Buff, now)) return false;
            hero.Auras.ConsumeStack(Buff, now);
            return true;
        });
    }
}
