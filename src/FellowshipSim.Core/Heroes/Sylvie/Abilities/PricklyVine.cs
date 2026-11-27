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

    /// <summary>Raised as a throw deals its damage (Symbiosis).</summary>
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
        var vine = new PricklyVineSpawn(ctx.CurrentTime + SimTime.FromSeconds(VineSeconds));
        Sylvie.Garden.AddVine(vine);
        var first = target;
        // Game data (game-data-authority): the Haste attribute is the throws' damage factor, taken at the spawn as
        // SetByCaller.DamageScale (spawner ubergraph 103 to 330); the 3 s FiringPeriod has no haste (turret 6619, 6927).
        double haste = 1.0 + Owner.GetHaste(ctx.CurrentTime);
        // A commanded vine's throws stop with no wither: it withers at the end of Enfeebling Rootsap (Command).
        vine.FirstThrow = ctx.Schedule(SimTime.FromSeconds(FirstThrowSeconds), c =>
            vine.Throws = PeriodicEffect.Begin(c, Name, VineSeconds - FirstThrowSeconds, ThrowPeriod, tickOnStart: true, partialFinalTick: false,
                onTick: (t, _) => Throw(t, ref first, haste),
                onEnd: (t, stopped) => { if (!stopped) Wither(t); }, damageLogId: DamageLogId), Name);
    }

    /// <summary>
    /// Enfeebling Rootsap's vine: the uncommanded vine ending first throws no more from now and withers
    /// <paramref name="seconds"/> from now, past its own end too. False with no uncommanded vine. Game data
    /// (game-data-authority): the handler commands the vine with the least <c>DespawnTimer</c> left that no Rootsap commands
    /// (<c>AC_Mosse_ProjectileTurretHandler</c> ubergraph 84 to 939, 2625); its fire timers return while
    /// <c>CustomChannelTargetActive</c> is set (<c>BP_Mosse_ProjectileTurret</c> ubergraph 7540, 7570); it begins to wither
    /// as effect 2232 leaves the enemy (7689 to 7735), and its own lifetime's end waits for that (5329 to 5359). The vine
    /// counts for Flutterfly Healing until then (<c>GMMC_Mosse_PinkButterfly_IncreasedHealPerVine</c> reads
    /// <c>SpawnedTurrets</c>).
    /// </summary>
    public bool Command(SimulationContext ctx, double seconds)
    {
        if (Sylvie.Garden.FirstUncommandedVine(ctx.CurrentTime) is not { } vine) return false;
        vine.Commanded = true;
        vine.FirstThrow.Cancel();
        vine.Throws?.Stop(ctx);
        var withers = ctx.CurrentTime + SimTime.FromSeconds(seconds);
        vine.Ends = withers;
        ctx.ScheduleAt(withers, Wither, "Prickly Vine withers");
        return true;
    }

    /// <summary>
    /// The first throw's seconds after the vine's spawn. Combat logs: 1.605 s (xkGbdm8aNDwTcgjF fight 17, the cast at 15.704 and
    /// its first hit at 17.309), the throws then 3 s apart. UNVERIFIED: a second fight.
    /// </summary>
    public const double FirstThrowSeconds = 1.6;

    private void Throw(SimulationContext ctx, ref EnemyTarget? target, double haste)
    {
        // In a replay the throw strikes the log's target of this hit (each vine picks its own enemy).
        if (Owner.FollowsLog && ctx.Outcomes.SelectTargets(DamageLogId, ctx.ActiveEnemies, ctx) is [var logged, ..]) target = logged;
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
