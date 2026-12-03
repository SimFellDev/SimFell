using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Core.Heroes.Ardeos.Talents;

public partial class AgonizingBlaze : Talent
{
    public const int MaxStacks = 10;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var searing = hero.GetAbility<SearingBlaze>()?.Dot;
        if (searing == null) return;
        searing.DamagePerTickDealt = Constants.StackingBoostPerStackDamageIncrease;
        searing.MaxTicksCounted = MaxStacks;
    }
}
