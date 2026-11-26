namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

/// <summary>
/// Ability 1057: "Summon a Prickly Vine for 27 seconds to continuously fling thorns at target enemy, dealing (75.9% of
/// Intellect) magic damage every 3 seconds. For each Prickly Vine you have active, all Flutterfly Healing is increased by 3%.
/// Prickly Vines deal increased damage equal to your Haste. Each Prickly Vine spawns 1 Boomshroom when it withers." 2
/// charges of 9 s, 18 Mana. Each throw is effect 1440 (<c>HeroMagicalDirect</c>, duration 27), logged as 1001440. Vines also
/// come from Fluttercall: Jubilee, Unrelenting Thicket and each Spirit Refund (<see cref="Spawn"/>).
/// </summary>
public partial class PricklyVine : SylvieAbility
{
    public const int VineEffectId = 1440;

    /// <summary>Effect 1440's duration: a vine's seconds.</summary>
    public const double VineSeconds = 27;

    /// <summary>The ability's <c>PricklyVinePeriod</c> placeholder: 3 s between throws.</summary>
    public const double ThrowPeriod = 3;

    /// <summary>The ability text: "all Flutterfly Healing is increased by 3%" for each vine.</summary>
    public const double FlutterflyHealingPerVine = 0.03;

    /// <summary>Boomshrooms a withered vine leaves (the ability text).</summary>
    public const int Boomshrooms = 1;

    /// <summary>Factors of each throw (Symbiosis).</summary>
    public List<Func<SimulationContext, double>> ThrowMultipliers { get; } = new();

    /// <summary>Raised as a throw lands (Symbiosis).</summary>
    public event Action<SimulationContext>? Thrown;

    /// <summary>Raised as a vine withers (Nurtured Haven).</summary>
    public event Action<SimulationContext>? Withered;

    public PricklyVine(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Constants.ProjectileTurretDamageIntellectCoefficient;
        ManaCost = AbilityCost;
        SetCooldown(AbilityCooldown, AbilityCharges);
        DamageLogId = LogIds.Effect(VineEffectId);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        TriggerCooldown(ctx);
        Spawn(ctx, target);
    }

    /// <summary>A vine throwing at <paramref name="target"/> (the hero's target once it is gone) for <see cref="VineSeconds"/>.</summary>
    public void Spawn(SimulationContext ctx, EnemyTarget? target)
    {
        Sylvie.Garden.AddVine(ctx.CurrentTime + SimTime.FromSeconds(VineSeconds));
        var first = target;
        // Game data (game-data-authority): the Haste attribute is the throws' damage factor, taken at the spawn as
        // SetByCaller.DamageScale (spawner ubergraph 103 to 330); the 3 s FiringPeriod has no haste (turret 6619, 6927).
        double haste = 1.0 + Owner.GetHaste(ctx.CurrentTime);
        PeriodicEffect.Begin(ctx, Name, VineSeconds, ThrowPeriod, tickOnStart: false, partialFinalTick: false,
            onTick: (c, _) => Throw(c, ref first, haste),
            onEnd: (c, _) => Wither(c), damageLogId: DamageLogId);
    }

    private void Throw(SimulationContext ctx, ref EnemyTarget? target, double haste)
    {
        if (target is not { IsSleeping: false } || !ctx.ActiveEnemies.Contains(target))
            target = Owner.CurrentTarget is { IsSleeping: false } current && ctx.ActiveEnemies.Contains(current) ? current
                : ctx.ActiveEnemies.Count > 0 ? ctx.ActiveEnemies[0] : null;
        if (target == null) return;
        double factor = haste;
        for (int i = 0; i < ThrowMultipliers.Count; i++) factor *= ThrowMultipliers[i](ctx);
        DealDamage(ctx, target, factor);
        Thrown?.Invoke(ctx);
    }

    private void Wither(SimulationContext ctx)
    {
        Sylvie.Shroomsplosion.Bud(ctx, Boomshrooms);
        Withered?.Invoke(ctx);
    }
}
