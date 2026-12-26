namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class MacabreStratagem : MaraAbility
{
    public MacabreStratagem(Mara owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        IgnoresGcd = true;
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        if (!Mara.HasMacabreStratagem)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs the Macabre Stratagem talent" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var now = ctx.CurrentTime;
        TriggerCooldown(ctx);
        if (Mara.Auras.HasAura(MatriarchMacabre.Buff, now)) Mara.Auras.Extend(MatriarchMacabre.Buff, SimTime.FromSeconds(Tuned.AbilityDuration));
        else Mara.Auras.Apply(Tunings.Aura(MatriarchMacabre.Buff).WithDuration(Tuned.AbilityDuration), now);
    }
}
