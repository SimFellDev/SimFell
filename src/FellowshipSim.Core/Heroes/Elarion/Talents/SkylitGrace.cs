using FellowshipSim.Core.Heroes.Elarion.Abilities;

namespace FellowshipSim.Core.Heroes.Elarion.Talents;

public partial class SkylitGrace : Talent
{
    public const double Acceleration = 1.2;

    public static readonly AuraDef Buff = AuraDef.Internal("Skylit Grace", 0, maxStacks: 99);

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<StarfallVolley>() is not { } starfall || hero.GetAbility<SkystridersGrace>() is not { } grace) return;
        starfall.VolleyBegan += ctx => VolleysChanged(hero, starfall, ctx);
        starfall.VolleyEnded += ctx => VolleysChanged(hero, starfall, ctx);
        hero.CooldownAccelerations.Add((ability, now) => ability == grace ? Tuned.Acceleration * hero.Auras.GetStacks(Buff, now) : 0.0);
        hero.CooldownAccelerationAuraIds.Add(Buff.Id);
    }

    private static void VolleysChanged(Hero hero, StarfallVolley starfall, SimulationContext ctx)
    {
        if (starfall.ActiveCount > 0) hero.Auras.Apply(Buff, ctx.CurrentTime, setStacks: starfall.ActiveCount);
        else hero.Auras.Remove(Buff, ctx.CurrentTime);
    }
}
