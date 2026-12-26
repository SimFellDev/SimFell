using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Core.Heroes.Gunde.Talents;

public partial class MurderOfCrows : Talent
{
    public const int EffectId = 3250;
    public const double BuffSeconds = 12.0;
    public const int Stacks = 2;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, EffectId, t.Of<Tuning>().BuffSeconds, t.Of<Tuning>().Stacks));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is Rupture && Tuned.Stacks > 0) hero.Auras.Apply(Buff, now, setStacks: Tuned.Stacks);
        };
        hero.GuaranteedSpiritRefunds.Add(now =>
        {
            if (!hero.Auras.HasAura(Buff, now)) return false;
            hero.Auras.ConsumeStack(Buff, now);
            return true;
        });
    }
}
