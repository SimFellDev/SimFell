using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Engine;

public sealed class ManaRegeneration
{
    public const double SpiritOfHeroismRateMultiplier = 3.0;

    public const double SpiritOfHeroismTickTimeMultiplier = 0.5;

    private readonly Hero _hero;
    private readonly ResourceDef _mana;

    public ManaRegeneration(Hero hero, ResourceDef mana, double rate, double tickSeconds, double outOfCombatRate, double outOfCombatTickSeconds)
    {
        _hero = hero;
        _mana = mana;
        Rate = rate;
        TickSeconds = tickSeconds;
        OutOfCombatRate = outOfCombatRate;
        OutOfCombatTickSeconds = outOfCombatTickSeconds;
    }

    public double Rate { get; }
    public double TickSeconds { get; }
    public double OutOfCombatRate { get; }
    public double OutOfCombatTickSeconds { get; }

    public List<Func<SimTime, double>> Multipliers { get; } = new();

    public double TickPeriod(SimTime now)
    {
        var seconds = _hero.Auras.HasAura(_hero.SpiritOfHeroismAura, now) ? TickSeconds * SpiritOfHeroismTickTimeMultiplier : TickSeconds;
        var frames = Math.Ceiling(seconds / PeriodicEffect.ServerFrameSeconds - Tolerance.CountRounding);
        return Math.Max(1.0, frames) * PeriodicEffect.ServerFrameSeconds;
    }

    public double PerTick(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        var perTick = _mana.Max * (ctx.ActiveEnemies.Count > 0 ? Rate : OutOfCombatRate);
        for (var i = 0; i < Multipliers.Count; i++) perTick *= Multipliers[i](now);
        if (_hero.Auras.HasAura(_hero.SpiritOfHeroismAura, now)) perTick *= SpiritOfHeroismRateMultiplier;
        return perTick;
    }

    public double PerSecond(SimulationContext ctx) => PerTick(ctx) / TickPeriod(ctx.CurrentTime);

    public void Start(SimulationContext ctx)
    {
        if (TickSeconds != OutOfCombatTickSeconds)
            throw new InvalidOperationException($"{_hero.Name}'s Mana ticks every {TickSeconds} s in combat and {OutOfCombatTickSeconds} s out of it.");
        void Tick(SimulationContext context)
        {
            _hero.GainResource(_mana, PerTick(context), context);
            context.Schedule(SimTime.FromSeconds(TickPeriod(context.CurrentTime)), Tick, "Mana regeneration");
        }
        ctx.Schedule(SimTime.FromSeconds(TickPeriod(ctx.CurrentTime)), Tick, "Mana regeneration");
    }
}
