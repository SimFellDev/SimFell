namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

public partial class RadiantBlast : VigourAbility
{
    public const double MembersHealed = 3.071;

    public event Action<SimulationContext>? Blasted;

    public double NextCastCritBonus { get; set; }

    public RadiantBlast(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Constants.DamageIntellectCoefficient;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
        ManaCost = AbilityCost;
        AoeTargetThreshold = Constants.TargetCountThreshold;
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        if (Vigour.Auras.HasAura(AvatarOfLight.Buff, ctx.CurrentTime) && Vigour.ManaHeld >= ManaCostNow(ctx))
        {
            refusal = default;
            return true;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var now = ctx.CurrentTime;
        var avatar = Vigour.Auras.HasAura(AvatarOfLight.Buff, now);
        if (!avatar) TriggerCooldown(ctx);
        PayMana(ctx);
        var critBonus = NextCastCritBonus;
        NextCastCritBonus = 0.0;
        var saved = CritChanceBonus;
        CritChanceBonus += critBonus;
        try
        {
            HealArea(ctx, Constants.HealIntellectCoefficient, MembersHealed);
            var enemies = ctx.ActiveEnemies.Count > 0 ? ctx.ActiveEnemies : target is { IsSleeping: false } ? [target] : [];
            var dealt = enemies.Count == 0 ? 0.0 : DealAoeDamage(ctx, enemies, avatar ? AvatarOfLight.Constants.DamageMultiplier : 1.0, extraCritChance: 0.0);
            if (dealt > 0) Vigour.GainRunes(Constants.RuneResourceGeneration, ctx);
        }
        finally
        {
            CritChanceBonus = saved;
        }
        Blasted?.Invoke(ctx);
    }
}
