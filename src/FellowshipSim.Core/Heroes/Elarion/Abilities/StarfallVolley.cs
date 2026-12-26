namespace FellowshipSim.Core.Heroes.Elarion.Abilities;

public partial class StarfallVolley : ElarionAbility
{
    public static readonly ProcKey ArrowProcKey = ProcKey.Of("starfall_volley_arrow");

    public double ExtraDurationSeconds { get; set; }

    public double MainTargetMultiplier { get; set; } = 1.0;

    public event Action<SimulationContext>? VolleyBegan;

    public event Action<SimulationContext>? VolleyEnded;

    private readonly List<Volley> _volleys = new();

    public StarfallVolley(Elarion owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        var tuned = Tunings.Of<Tuning>();
        TargetedOffensive = true;
        BaseCoefficient = tuned.AgilityCoefficient;
        FocusCost = tuned.Cost;
        SetCooldown(AbilityCooldown);
        AoeTargetThreshold = tuned.TargetCountThreshold;
    }

    public int ActiveCount => _volleys.Count;

    public void Extend(SimulationContext ctx, double seconds)
    {
        foreach (var volley in _volleys)
        {
            volley.End += SimTime.FromSeconds(seconds);
            volley.Ending?.Cancel();
            ScheduleEnd(ctx, volley);
        }
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        Pay(ctx, CostAt(ctx.CurrentTime));
        var volley = new Volley(target, ctx.CurrentTime + SimTime.FromSeconds(Tuned.AbilityDuration + ExtraDurationSeconds),
            Tuned.AbilityPeriod / (1.0 + Owner.GetHaste(ctx.CurrentTime)));
        _volleys.Add(volley);
        VolleyBegan?.Invoke(ctx);
        ScheduleEnd(ctx, volley);
        Pelt(ctx, volley);
    }

    private void ScheduleEnd(SimulationContext ctx, Volley volley) => volley.Ending = ctx.ScheduleAt(volley.End, c => EndVolley(c, volley), Name);

    private void EndVolley(SimulationContext ctx, Volley volley)
    {
        if (volley.Timer is { IsPending: true } timer && timer.Time <= ctx.CurrentTime)
        {
            volley.Ending = ctx.ScheduleAt(ctx.CurrentTime, c => EndVolley(c, volley), Name);
            return;
        }
        volley.Timer?.Cancel();
        _volleys.Remove(volley);
        VolleyEnded?.Invoke(ctx);
    }

    private void Pelt(SimulationContext ctx, Volley volley)
    {
        var enemies = ctx.ActiveEnemies;
        var struck = new List<EnemyTarget>(enemies.Count);
        for (var i = 0; i < enemies.Count; i++)
        {
            if (ctx.Outcomes.RollProc(ArrowProcKey, 1.0, ctx, enemies[i])) struck.Add(enemies[i]);
        }
        var falloff = struck.Count > Tuned.TargetCountThreshold ? Math.Sqrt((double)Tuned.TargetCountThreshold / struck.Count) : 1.0;
        for (var i = 0; i < struck.Count; i++)
        {
            var enemy = struck[i];
            DealDamage(ctx, enemy, damageMultiplier: falloff * (enemy == volley.Target ? MainTargetMultiplier : 1.0));
        }
        volley.Timer = ctx.Schedule(SimTime.FromSeconds(volley.PeriodSeconds), c => Pelt(c, volley), Name);
    }

    public override void ResetState() => _volleys.Clear();

    private sealed class Volley(EnemyTarget target, SimTime end, double periodSeconds)
    {
        public EnemyTarget Target { get; } = target;
        public SimTime End { get; set; } = end;
        public double PeriodSeconds { get; } = periodSeconds;
        public ScheduledEvent? Timer { get; set; }
        public ScheduledEvent? Ending { get; set; }
    }
}
