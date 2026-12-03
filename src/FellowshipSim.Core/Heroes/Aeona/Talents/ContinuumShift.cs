namespace FellowshipSim.Core.Heroes.Aeona.Talents;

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
