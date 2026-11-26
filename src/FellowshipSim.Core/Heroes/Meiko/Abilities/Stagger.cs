namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

/// <summary>
/// Ability 1116: "Interrupt the target's spellcasting and prevent it from casting for 4 sec. Must interrupt a spell, or it
/// will have no effect. Can be used during Global Cooldown". 12 second cooldown. Combat logs: Meiko's interrupts are
/// Stagger's, 10 in 7Zmfx9gq6HjvThzc fight 2 (Frenzy 2039 among them) and 13 in GXFz3pZ94aQr2chV fight 3 (Sinnari's Wrath
/// 1618 among them).
/// </summary>
public partial class Stagger : MeikoAbility
{
    public Stagger(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        if (target is { IsCasting: true }) ctx.Interrupt(target);
    }
}
