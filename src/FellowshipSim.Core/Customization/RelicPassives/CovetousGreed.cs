namespace FellowshipSim.Core.Customization.RelicPassives;

public partial class CovetousGreed : RelicPassive
{
    public const double GemPowerBonus = 1.25;

    public override int Id => RelicPassiveId;
    public override string Name => RelicPassiveName;
    public override IReadOnlyList<RelicItem> Items => RelicPassiveItems;
    public override double GemPowerMultiplier => GemPowerBonus;

    public override void Bind(Hero hero) { }
}
