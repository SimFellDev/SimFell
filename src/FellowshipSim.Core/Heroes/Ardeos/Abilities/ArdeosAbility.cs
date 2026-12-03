namespace FellowshipSim.Core.Heroes.Ardeos.Abilities;

public abstract class ArdeosAbility : Ability
{
    protected ArdeosAbility(Ardeos owner, int id, string name, AbilityCategory category = AbilityCategory.None)
        : base(owner, id, name, category) { }

    protected Ardeos Ardeos => (Ardeos)Owner;
}
