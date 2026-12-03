namespace FellowshipSim.Core.Dungeons.Affixes;

public sealed partial class Ultimatum : DungeonAffix
{
    public const double CooldownReduction = 0.10;

    public override int Id => AffixId;
    public override string Name => AffixName;

    public override void ApplyToHero(Hero hero) => hero.Stats.CooldownReductionPct += CooldownReduction;

    internal override void Begin(AffixRun run)
    {
        double before = run.Hero.Stats.CooldownReductionPct;
        ApplyToHero(run.Hero);
        double during = run.Hero.Stats.CooldownReductionPct;
        run.Ended += _ => run.Hero.Stats.CooldownReductionPct = before + (run.Hero.Stats.CooldownReductionPct - during);
    }
}
