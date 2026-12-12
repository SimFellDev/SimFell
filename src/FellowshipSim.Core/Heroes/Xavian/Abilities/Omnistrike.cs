namespace FellowshipSim.Core.Heroes.Xavian.Abilities;

public partial class Omnistrike : XavianAbility
{
    public static readonly ProcKey ProcKey = ProcKey.Of("omnistrike_swift_reprieval");

    public const double SunstruckManaBase = 100;
    public const double SunstruckManaPerAdditionalStack = 50;

    public double DamagePerSunstruckStack { get; set; }

    public event Action<SimulationContext>? Struck;

    public Omnistrike(Xavian owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Constants.DamageStrengthCoefficient;
        SetCooldown(AbilityCooldown, scalesWithHaste: true);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        var now = ctx.CurrentTime;
        var enemies = Area(ctx, target);
        if (enemies.Count > AbilityMaxTargets) enemies = enemies.Take(AbilityMaxTargets).ToList();
        var struck = ctx.Outcomes.SelectTargets(DamageLogId, enemies, ctx);

        var consumed = 0;
        for (var i = 0; i < struck.Count; i++) consumed += struck[i].Auras.GetStacks(SunStrike.Sunstruck, now);
        var multiplier = 1.0 + DamagePerSunstruckStack * consumed;
        DealToEach(ctx, struck, Constants.DamageScalingTargetCountThreshold, multiplier);

        if (consumed > 0)
        {
            for (var i = 0; i < struck.Count; i++) struck[i].Auras.Remove(SunStrike.Sunstruck, now);
            Xavian.GainMana(SunstruckManaBase + SunstruckManaPerAdditionalStack * (consumed - 1), ctx, target);
        }
        Owner.GainResource(Hero.SpiritPoints, Constants.SpiritPointGain, ctx);
        if (ctx.Outcomes.RollProc(ProcKey, Constants.ResourceProcChance, ctx)) Xavian.GrantSwiftReprieval(ctx);
        Struck?.Invoke(ctx);
        Xavian.RaiseOffensiveAbilityUsed(ctx, this);
    }
}
