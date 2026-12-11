namespace FellowshipSim.Core.Heroes.Aeona.Talents;

public partial class EchoesOfDivinity : Talent
{
    public const int BuffEffectId = 2818;

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId, Constants.StaggerRemovalOverTimeDuration);

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        var chains = new Dictionary<PartyMember, int>();
        SimulationContext? fight = null;
        aeona.StaggerCleansed += (ctx, ability, member, _) =>
        {
            if (ability is not (Abilities.AmendFate or Abilities.RestoreContinuity)) return;
            if (!ReferenceEquals(fight, ctx))
            {
                chains.Clear();
                fight = ctx;
            }
            member.Actor.Auras.Apply(Buff, ctx.CurrentTime);
            int chain = chains[member] = chains.GetValueOrDefault(member) + 1;
            int left = (int)Math.Round(Constants.StaggerRemovalOverTimeDuration / (double)Constants.StaggerRemovalOverTimeTickInterval);
            void Tick(SimulationContext c)
            {
                if (chains.GetValueOrDefault(member) != chain || left-- <= 0) return;
                aeona.DeferredFate.Cleanse(member, Constants.StaggerRemovalOverTimePercentageOfMaxHealth * aeona.MaxHealth(c.CurrentTime));
                if (left > 0) c.Schedule(SimTime.FromSeconds(Constants.StaggerRemovalOverTimeTickInterval), Tick, TalentName);
            }
            ctx.Schedule(SimTime.FromSeconds(Constants.StaggerRemovalOverTimeTickInterval), Tick, TalentName);
        };
    }
}
