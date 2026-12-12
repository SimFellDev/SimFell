namespace FellowshipSim.Core.Heroes.Mara.Abilities;

public partial class BroodingShadows : MaraAbility
{
    public const int StealthEffectId = 1591;

    public static readonly AuraDef Stealth = AuraDef.Effect("Brooding Shadows", StealthEffectId);

    private SimTime _paddingEndsAt;

    public BroodingShadows(Mara owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown, AbilityCharges, scalesWithHaste: true);
        IgnoresGcd = true;
    }

    public override AuraDef? RecastEnds => Stealth;

    public void ResetState() => _paddingEndsAt = SimTime.Zero;

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        if (ctx.CurrentTime < _paddingEndsAt)
        {
            refusal = new(CastRefusalKind.Cooldown, explain ? $"{Name} in its padding cooldown ({(_paddingEndsAt - ctx.CurrentTime).TotalSeconds:F2}s remaining)" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override SimTime NextCastChange(SimulationContext ctx) =>
        ctx.CurrentTime < _paddingEndsAt ? _paddingEndsAt : base.NextCastChange(ctx);

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var now = ctx.CurrentTime;
        _paddingEndsAt = now + SimTime.FromSeconds(Constants.PaddingCooldown / (1.0 + Mara.GetHaste(now)));
        if (Mara.IsStealthed(now)) Mara.Auras.Remove(Stealth, now);
        else Mara.Auras.Apply(Stealth, now);
    }

    public void EndedBySecondarySkill(SimulationContext ctx)
    {
        if (ctx.ActiveEnemies.Count > 0) TriggerCooldown(ctx);
    }
}
