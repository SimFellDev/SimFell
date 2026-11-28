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

    /// <summary>Raised as a vine begins to wither (Nurtured Haven).</summary>
    public event Action<SimulationContext>? Withered;

    public PricklyVine(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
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

    /// <summary>
    /// The seconds from a vine's first throw to its wither: <c>DespawnTimer</c> less the first launch, (27 + 1 + r + 0.3052 + 1) −
    /// (r + 1 + 0.3052) = 27 + 1, so throws at 0 to 27 s, 10 of them. Game data (game-data-authority, <c>BP_Mosse_ProjectileTurret</c>
    /// ubergraph 7017 to 7253: <c>DespawnTimer</c> at <c>Lifetime</c> + <c>SpawnDuration</c> + <c>RandomSpawnDelay</c> +
    /// <c>AnimationProjectileFireDelay</c> + 1; 6927: <c>FireProjectileTimer</c>'s first launch at <c>RandomSpawnDelay</c> +
    /// <c>SpawnDuration</c> + <c>AnimationProjectileFireDelay</c>; 7339 to 7465: <c>TimeToDeactivate</c> pauses the timers).
    /// Combat logs, xkGbdm8aNDwTcgjF fight 17: the vine cast at 15.704 hits 65.1 from 17.309 to 44.222, 10 throws.
    /// </summary>
    public const double ThrowingSeconds = VineSeconds + 1;

    /// <summary>
    /// The seconds from a vine's wither to its destroy: <c>StartDespawn</c>'s <c>Delay(2)</c> before <c>K2_DestroyActor</c>
    /// (game data, game-data-authority: <c>BP_Mosse_ProjectileTurret</c> ubergraph 4490). The wither raises the Despawned event
    /// (4435; Nurtured Haven); the destroy's EndPlay leaves the Boomshroom (4876) and takes the vine off <c>SpawnedTurrets</c>
    /// (4647), whose count is the Flutterfly Healing's (<c>GMMC_Mosse_PinkButterfly_IncreasedHealPerVine</c> 174 to 630).
    /// </summary>
    public const double WitherSeconds = 2;

    /// <summary>A vine throwing at <paramref name="target"/> (the hero's target once it is gone) for <see cref="ThrowingSeconds"/>.</summary>
    public void Spawn(SimulationContext ctx, EnemyTarget? target)
    {
        var withers = ctx.CurrentTime + SimTime.FromSeconds(FirstThrowSeconds + ThrowingSeconds);
        var vine = new PricklyVineSpawn(withers + SimTime.FromSeconds(WitherSeconds)) { WitherStarts = withers };
        Sylvie.Garden.AddVine(vine);
        var first = target;
        // Game data (game-data-authority): the Haste attribute is the throws' damage factor, taken at the spawn as
        // SetByCaller.DamageScale (spawner ubergraph 103 to 330); the 3 s FiringPeriod has no haste (turret 6619, 6927).
        double haste = 1.0 + Owner.GetHaste(ctx.CurrentTime);
        // A commanded vine's throws stop with no wither: it withers at the end of Enfeebling Rootsap (Command).
        vine.FirstThrow = ctx.Schedule(SimTime.FromSeconds(FirstThrowSeconds), c =>
            vine.Throws = PeriodicEffect.Begin(c, Name, ThrowingSeconds, ThrowPeriod, tickOnStart: true, partialFinalTick: false,
                onTick: (t, _) => Throw(t, ref first, haste),
                onEnd: (t, stopped) => { if (!stopped) Wither(t); }, damageLogId: DamageLogId), Name);
    }

    /// <summary>
    /// Enfeebling Rootsap's vine: the uncommanded vine ending first throws no more from now, withers
    /// <paramref name="seconds"/> from now, past its own end too, and is destroyed <see cref="WitherSeconds"/> later. False with
    /// no uncommanded vine. Game data (game-data-authority): the handler commands the vine with the least <c>DespawnTimer</c>
    /// left that no Rootsap commands (<c>AC_Mosse_ProjectileTurretHandler</c> ubergraph 84 to 939, 2625); its fire timers
    /// return while <c>CustomChannelTargetActive</c> is set (<c>BP_Mosse_ProjectileTurret</c> ubergraph 7540, 7570); it begins
    /// to wither as effect 2232 leaves the enemy (7689 to 7735), and its own lifetime's end waits for that (5329 to 5359).
    /// </summary>
    public bool Command(SimulationContext ctx, double seconds)
    {
        if (Sylvie.Garden.FirstUncommandedVine(ctx.CurrentTime) is not { } vine) return false;
        vine.Commanded = true;
        vine.FirstThrow.Cancel();
        vine.Throws?.Stop(ctx);
        var withers = ctx.CurrentTime + SimTime.FromSeconds(seconds);
        vine.WitherStarts = withers;
        vine.Ends = withers + SimTime.FromSeconds(WitherSeconds);
        ctx.ScheduleAt(withers, Wither, "Prickly Vine withers");
        return true;
    }

    /// <summary>
    /// The first throw's seconds after the vine's spawn. Combat logs: 1.605 s (xkGbdm8aNDwTcgjF fight 17, the cast at 15.704 and
    /// its first hit at 17.309), the throws then 3 s apart. Game data (game-data-authority, <c>BP_Mosse_ProjectileTurret</c>
    /// ubergraph 523, 6927): the first launch is at r + 1 + 0.3052 s, r of 0 to 0.4 s, before the thorn's flight.
    /// UNVERIFIED: a second fight.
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

    /// <summary>The wither (Nurtured Haven), then the destroy <see cref="WitherSeconds"/> later with its Boomshroom.</summary>
    private void Wither(SimulationContext ctx)
    {
        Withered?.Invoke(ctx);
        ctx.Schedule(SimTime.FromSeconds(WitherSeconds), c => Sylvie.Shroomsplosion.Bud(c, Boomshrooms), "Prickly Vine destroyed");
    }
}
