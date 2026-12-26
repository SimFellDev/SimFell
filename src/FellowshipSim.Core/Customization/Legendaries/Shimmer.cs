using FellowshipSim.Core.Heroes.Elarion;
using FellowshipSim.Core.Heroes.Elarion.Abilities;

namespace FellowshipSim.Core.Customization.Legendaries;

public partial class Shimmer : Legendary
{
    public const int DebuffEffectId = 2362;

    public static readonly AuraDef Debuff = AuraDef.Tuned(t => AuraDef.Effect("Shimmer", DebuffEffectId,
        t.Of<Tuning>().IncreasedIncomingDamageDebuffDuration, t.Of<Tuning>().IncreasedIncomingDamageDebuffMaxStacks));

    public override void Bind(Hero hero)
    {
        if (hero is not Elarion || hero.GetAbility<HighwindArrow>() is not { } highwind) return;
        hero.Register(Debuff);
        highwind.Hit += (in DamageContext hit) =>
        {
            if (Tuned.IncreasedIncomingDamageDebuffMaxStacks > 0) hit.Target?.Auras.Apply(Debuff, hit.Timestamp);
        };
        hero.TargetDamageMultipliers.Add((target, now) =>
            Math.Max(0.0, 1.0 + (Tuned.IncreasedIncomingDamageDebuffIncomingDamageMultiplier - 1.0) * target.Auras.GetStacks(Debuff, now)));
    }
}
