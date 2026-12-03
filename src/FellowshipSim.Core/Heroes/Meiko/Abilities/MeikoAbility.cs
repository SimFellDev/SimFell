namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

public abstract class MeikoAbility : Ability
{
    protected MeikoAbility(Meiko owner, int id, string name, AbilityCategory category = AbilityCategory.None)
        : base(owner, id, name, category) { }

    protected Meiko Meiko => (Meiko)Owner;
}
