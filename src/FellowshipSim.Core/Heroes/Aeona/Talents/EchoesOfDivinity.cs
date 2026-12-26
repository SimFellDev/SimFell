namespace FellowshipSim.Core.Heroes.Aeona.Talents;

public partial class EchoesOfDivinity : Talent
{
    public const int BuffEffectId = 2818;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, BuffEffectId,
        t.Of<Tuning>().StaggerRemovalOverTimeDuration));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        var cleanses = new Dictionary<PartyMember, PeriodicEffect>();
        SimulationContext? fight = null;
        aeona.StaggerCleansed += (ctx, ability, member, _) =>
        {
            if (ability is not (Abilities.AmendFate or Abilities.RestoreContinuity)) return;
            if (!ReferenceEquals(fight, ctx))
            {
                cleanses.Clear();
                fight = ctx;
            }
            member.Actor.Auras.Apply(Buff, ctx.CurrentTime);
            if (cleanses.TryGetValue(member, out var earlier)) earlier.Stop(ctx);
            cleanses[member] = PeriodicEffect.Begin(ctx, TalentName, Tuned.StaggerRemovalOverTimeDuration, Tuned.StaggerRemovalOverTimeTickInterval,
                tickOnStart: false, partialFinalTick: false,
                onTick: (c, _) => aeona.DeferredFate.Cleanse(member,
                    Tuned.StaggerRemovalOverTimePercentageOfMaxHealth * aeona.MaxHealth(c.CurrentTime)));
        };
    }
}
