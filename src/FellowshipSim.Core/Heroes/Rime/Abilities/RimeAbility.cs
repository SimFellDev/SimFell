using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Core.Heroes.Rime.Abilities;

public abstract class RimeAbility : Ability
{
    protected RimeAbility(Rime owner, int id, string name, AbilityCategory category = AbilityCategory.None)
        : base(owner, id, name, category) { }

    protected Rime Rime => (Rime)Owner;
}
