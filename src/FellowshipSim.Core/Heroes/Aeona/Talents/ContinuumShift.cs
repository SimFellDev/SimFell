namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 621: "Your Entropy's Claim deals 25% more damage. When you cast Unfolding Doom, Your next Time Shard, Echoes of Ruin,
/// or Entropy's Claim is enhanced. Time Shard's cast time is doubled and deals 900% more damage, generates 900% increased
/// Chrona, and heals all allies affected by your Aura of Deferred Fate for 100% of the damage dealt. Echoes of Ruin Applies to
/// up to 20 targets. Entropy's Claim Stuns the target while it is active." Entropy's Claim's damage times
/// <c>Constants.StunAndDamageIncreaseDamageScaler</c>; Unfolding Doom puts effect 2676 on Aeona until the next of the three
/// resolves. Combat logs (PFtrX9RZJxmv1QfT fight 2 @ 21.313 to 23.349, 47.202 to 49.339): 1002676 applied with each Unfolding
/// Doom and removed at the next Time Shard or Entropy's Claim cast, in all 87 cases.
/// </summary>
public partial class ContinuumShift : Talent
{
    public const int BuffEffectId = 2676;

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId);

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var aeona = (Aeona)hero;
        aeona.EntropysClaim.Erosion.AddDamageMultiplier(Constants.StunAndDamageIncreaseDamageScaler);
        aeona.UnfoldingDoom.Cast += ctx => aeona.Auras.Apply(Buff, ctx.CurrentTime);
        bool Held(SimTime now) => aeona.Auras.HasAura(Buff, now);
        void Spend(SimulationContext ctx) => aeona.Auras.Remove(Buff, ctx.CurrentTime);
        aeona.TimeShard.Enhanced = Held;
        aeona.TimeShard.EnhancedCast += Spend;
        aeona.EchoesOfRuin.Enhanced = Held;
        aeona.EchoesOfRuin.EnhancedCast += Spend;
        aeona.EntropysClaim.Enhanced = Held;
        aeona.EntropysClaim.EnhancedCast += Spend;
    }
}
