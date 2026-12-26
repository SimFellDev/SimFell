using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Heroes.Rime.Talents;

public partial class NavirsKeeper : Talent
{
    public const int BuffEffectId = 2730;
    public const int BuffStacks = 2;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Navir's Keeper", BuffEffectId, maxStacks: t.Of<Tuning>().BuffStacks));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is FlightOfTheNavir) hero.Auras.Apply(Buff, now, setStacks: Tuned.BuffStacks);
        };
    }
}
