namespace FellowshipSim.Core.Import;

public sealed class BuildOnlyHero(GameHeroRecord record, IReadOnlyList<TalentSlot> talentTree, MainStat mainStat, IReadOnlyDictionary<int, string> weaponNames)
    : Hero
{
    public override GameHeroRecord Record => record;

    public override IReadOnlyList<TalentSlot> TalentTreeSlots => talentTree;

    public override MainStat MainStat => mainStat;

    public override IReadOnlyDictionary<int, string> WeaponNames => weaponNames;

    public override void Initialize()
    {
    }

    public override void ResetForIteration() => ResetCombatState();
}
