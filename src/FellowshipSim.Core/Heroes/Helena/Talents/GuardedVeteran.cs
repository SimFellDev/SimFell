using FellowshipSim.Core.Heroes.Helena.Abilities;

namespace FellowshipSim.Core.Heroes.Helena.Talents;

public partial class GuardedVeteran : Talent
{
    public static readonly AuraDef Passive = AuraDef.Tuned(t => AuraDef.Internal(TalentName, 0,
        modifiers: StatModifier.Add(StatType.BlockChance, t.Of<Tuning>().IncreasedBlockChanceAdditionalBlockChance)));

    public static readonly AuraDef ShieldsUpBonus = AuraDef.Tuned(t => AuraDef.Internal($"{TalentName}: {ShieldsUp.AbilityName}",
        t.Of<ShieldsUp.Tuning>().AbilityDuration,
        modifiers: StatModifier.Add(StatType.BlockChance, t.Of<Tuning>().IncreasedBlockChanceAdditionalBlockChance)));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.PassiveAuras.Add(Passive);
        if (hero.GetAbility<ShieldsUp>() is { } shieldsUp) shieldsUp.Raised += ctx => hero.Auras.Apply(ShieldsUpBonus, ctx.CurrentTime);
    }
}
