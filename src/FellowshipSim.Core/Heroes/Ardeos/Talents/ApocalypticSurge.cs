using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Core.Heroes.Ardeos.Talents;

public partial class ApocalypticSurge : Talent
{
    public const int EffectId = 3176;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Apocalyptic Surge", EffectId, t.Of<Tuning>().BuffDuration, t.Of<Tuning>().MaxStacks));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var apocalypse = hero.GetAbility<Apocalypse>();
        if (apocalypse == null) return;
        apocalypse.CastTimeReductionSeconds += Tuned.ReducedCastTimeCastTimeReductionInSeconds;
        hero.GetAbility<Detonate>()?.FreeCastBuffs.Add(Buff);
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is Apocalypse) hero.Auras.Apply(Buff, now, stacks: Tuned.StacksGranted);
        };
    }
}
