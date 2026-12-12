namespace FellowshipSim.Core.Dungeons.Affixes;

public sealed partial class StormShield : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    public static readonly AuraDef Shield = AuraDef.Effect(AffixName, StormShieldEffectId, StormShieldDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, Constants.ShieldBuffIncomingDamageMultiplier));

    public static readonly AuraDef StormsFury = AuraDef.Effect("Storm's Fury", StormsFuryEffectId, StormsFuryDuration,
        modifiers: StatModifier.Add(StatType.CritChance, StormsFuryCritChance));

    internal override void Begin(AffixRun run)
    {
        void Bolt(SimulationContext ctx) => run.Hero.Auras.Apply(StormsFury, ctx.CurrentTime);
        _ = new ModifierTimer(run, Constants.SpawnPeriodMin, Constants.SpawnPeriodMax, paused: false, c =>
        {
            run.Hero.Auras.Apply(Shield, c.CurrentTime);
            c.Schedule(SimTime.FromSeconds(Constants.CountdownTimer), Bolt, "Storm Shield: Lightning Strike");
        });
    }
}
