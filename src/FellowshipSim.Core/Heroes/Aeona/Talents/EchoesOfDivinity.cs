namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 623: "Each time your Amend Fate or Restore Continuity cleanses Stagger from an ally, they are granted Echoes of
/// Divinity. Echoes of Divinity clears additional Stagger equal to 10% of the target's max health over 4 seconds." Effect 2818
/// on the member: <c>Constants.StaggerRemovalOverTimeTickInterval</c> s ticks for <c>Constants.StaggerRemovalOverTimeDuration</c>
/// s, each cleansing <c>Constants.StaggerRemovalOverTimePercentageOfMaxHealth</c> of the max health of the effect's
/// <c>backingSource</c>, the Source (Aeona). Combat logs (WcTBrQNX46m9axqP fight 12 @ 314.446): 1002818 applied with the Amend
/// Fate heal, 4000 ms. UNVERIFIED: the Source's max health over the text's target's.
/// </summary>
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
        aeona.StaggerCleansed += (ctx, ability, member, _) =>
        {
            if (ability is not (Abilities.AmendFate or Abilities.RestoreContinuity)) return;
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
