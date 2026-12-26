using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Core.Heroes.Ardeos.Talents;

public partial class CascadingInferno : Talent
{
    public const int EffectId = 3177;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Cascading Inferno", EffectId, maxStacks: t.Of<Tuning>().MaxStacks));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var wave = hero.GetAbility<InfernalWave>();
        if (wave == null) return;
        bool Ready(SimTime now) => hero.Auras.GetStacks(Buff, now) >= Tuned.StacksThreshold;
        wave.InstantCastSources.Add(Ready);
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (ability is Detonate) hero.Auras.Apply(Buff, now);
        };
        var empowered = false;
        hero.OnCastResolving += cast =>
        {
            empowered = false;
            if (cast.Ability != wave || !Ready(cast.Time)) return;
            empowered = true;
            hero.Auras.ConsumeStack(Buff, cast.Time, Tuned.StacksThreshold);
            cast.CritChance += Tuned.AdditionalCritChance;
        };
        wave.CinderMultipliers.Add(cast => empowered && cast.Ability == wave ? Tuned.ResourceMultiplier : 1.0);
    }
}
