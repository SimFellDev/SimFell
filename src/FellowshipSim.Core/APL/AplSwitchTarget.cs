namespace FellowshipSim.Core.APL;

public static class AplSwitchTarget
{
    public const string ActionName = "switch_target";

    public const string Label = "Switch target";

    public const string Description =
        "Sets the hero's current target to the enemy the target_if picks among the enemies in combat, and casts nothing. " +
        "The actions after this action run in the same decision and read the new target. " +
        "The target stays that enemy until it dies or another switch_target action runs. " +
        "In the if of the action, target.* and debuff.* refer to the enemy picked. " +
        "The action does not run while a cast or a channel runs.";
}
