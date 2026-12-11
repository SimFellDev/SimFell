namespace FellowshipSim.Core.Dungeons.Affixes;

public sealed partial class GreaterWarpstones : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    public static readonly AuraDef WarpingBurden = AuraDef.Effect("Warping Burden", WarpingBurdenEffectId, modifiers:
    [
        StatModifier.Increased(StatType.CooldownRecovery, WarpingBurdenCooldownRecovery),
        StatModifier.Increased(StatType.SpiritGenerationDamage, WarpingBurdenSpiritGenerationDamage),
        StatModifier.Increased(StatType.SpiritRegenPeriod, WarpingBurdenSpiritRegenPeriod),
    ]) with { KeepsOnDeath = true };

    public override void ApplyToHero(Hero hero) => hero.PassiveAuras.Add(WarpingBurden);

    internal override void Begin(AffixRun run)
    {
        run.Hero.Auras.Apply(WarpingBurden, run.Context.CurrentTime);
        run.Hero.RestartSpiritRegeneration(run.Context);
        run.Ended += c => run.Hero.Auras.Remove(WarpingBurden, c.CurrentTime);
    }
}
