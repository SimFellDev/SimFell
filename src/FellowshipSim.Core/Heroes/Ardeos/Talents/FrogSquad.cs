using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Core.Heroes.Ardeos.Talents;

public partial class FrogSquad : Talent
{
    public const int ExtraAttacks = 1;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var frogs = hero.GetAbility<FireFrogs>();
        if (frogs == null) return;
        frogs.Frogs += Tuned.FireFrogAbilityTalentExtraFrogsNumExtraFrogs;
        frogs.AttacksPerFrog += Tuned.ExtraAttacks;
        frogs.Attack.AddDamageMultiplier(Tuned.DirectDamageIncreaseDamageScale);
        frogs.Attack.DotFraction *= Tuned.DirectDamageIncreaseDamageScale;
    }
}
