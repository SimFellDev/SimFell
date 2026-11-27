using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

/// <summary>
/// Talent 645: "Your Block Chance is increased by 5%. You gain another 5% Block Chance while Shields Up is active." Tuning
/// <c>IncreasedBlockChance.AdditionalBlockChance</c> 0.05, under <c>Warmaster.Talent</c> and under
/// <c>Warmaster.DefenceBuff.Talent</c> (Shields Up, ability 984). Combat logs (19 Helena slices,
/// <c>data/research/tank-healer/wp14-helena/helena-logs.txt</c>): 18.8% of the landed physical hits outside Shields Up are
/// blocked, and 52.2% inside it.
/// </summary>
public partial class GuardedVeteran : Talent
{
    /// <summary>Block chance + 0.05 all fight (BlockChance Additive).</summary>
    public static readonly AuraDef Passive = AuraDef.Internal(TalentName, 0,
        modifiers: StatModifier.Add(StatType.BlockChance, Constants.IncreasedBlockChanceAdditionalBlockChance));

    /// <summary>Block chance + 0.05 more for each Shields Up's duration (BlockChance Additive).</summary>
    public static readonly AuraDef ShieldsUpBonus = AuraDef.Internal($"{TalentName}: {ShieldsUp.AbilityName}", ShieldsUp.AbilityDuration,
        modifiers: StatModifier.Add(StatType.BlockChance, Constants.IncreasedBlockChanceAdditionalBlockChance));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.PassiveAuras.Add(Passive);
        if (hero.GetAbility<ShieldsUp>() is { } shieldsUp) shieldsUp.Raised += ctx => hero.Auras.Apply(ShieldsUpBonus, ctx.CurrentTime);
    }
}
