using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Engine;

/// <summary>
/// A hero's passive Mana regeneration: each <see cref="TickSeconds"/>, the hero gains its max Mana times
/// <see cref="Rate"/> in combat (an enemy in combat) and times <see cref="OutOfCombatRate"/> out of combat, each scaled to
/// the tick (the hero record's base attributes <c>ManaRegenRate</c>, <c>ManaRegenTickTime</c>, <c>OutOfCombatManaRegenRate</c>
/// and <c>OutOfCombatManaRegenTickTime</c>), times each of <see cref="Multipliers"/>, and times
/// <see cref="SpiritOfHeroismMultiplier"/> while the hero has its Spirit of Heroism. The rule is the one Xavian's own
/// regeneration has had since his class was written (<c>Xavian.ManaPerSecond</c>).
/// </summary>
public sealed class ManaRegeneration
{
    /// <summary>
    /// Effects 2277 (the healers' Spirit of Heroism, "Mana regeneration is increased by 600%") and 2662 (Xavian's):
    /// ManaRegenRate MultiplyCompound 3 and ManaRegenTickTime MultiplyCompound 0.5, so 6 times the Mana every second.
    /// </summary>
    public const double SpiritOfHeroismMultiplier = 6.0;

    private readonly Hero _hero;
    private readonly ResourceDef _mana;

    /// <param name="hero">The hero gaining the Mana.</param>
    /// <param name="mana">The hero's Mana resource; its <see cref="ResourceDef.Max"/> is the max Mana.</param>
    /// <param name="rate">The record's <c>ManaRegenRate</c>: a share of max Mana each tick in combat.</param>
    /// <param name="tickSeconds">The record's <c>ManaRegenTickTime</c>.</param>
    /// <param name="outOfCombatRate">The record's <c>OutOfCombatManaRegenRate</c>.</param>
    /// <param name="outOfCombatTickSeconds">The record's <c>OutOfCombatManaRegenTickTime</c>.</param>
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

    /// <summary>Factors of the Mana every second a hero's own rules add (Xavian's Spirit, for one).</summary>
    public List<Func<SimTime, double>> Multipliers { get; } = new();

    /// <summary>The Mana every second now.</summary>
    public double PerSecond(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        bool inCombat = ctx.ActiveEnemies.Count > 0;
        double perSecond = inCombat ? _mana.Max * Rate / TickSeconds : _mana.Max * OutOfCombatRate / OutOfCombatTickSeconds;
        for (int i = 0; i < Multipliers.Count; i++) perSecond *= Multipliers[i](now);
        if (_hero.Auras.HasAura(_hero.SpiritOfHeroismAura, now)) perSecond *= SpiritOfHeroismMultiplier;
        return perSecond;
    }

    /// <summary>
    /// Starts the ticks for one fight: the first at <see cref="TickSeconds"/>, each the Mana of one tick at the rate of its
    /// time. One period serves in and out of combat, so a record with two different tick times is refused.
    /// </summary>
    public void Start(SimulationContext ctx)
    {
        if (TickSeconds != OutOfCombatTickSeconds)
            throw new InvalidOperationException($"{_hero.Name}'s Mana ticks every {TickSeconds} s in combat and {OutOfCombatTickSeconds} s out of it.");
        void Tick(SimulationContext c)
        {
            _hero.GainResource(_mana, PerSecond(c) * TickSeconds, c);
            c.Schedule(SimTime.FromSeconds(TickSeconds), Tick, "Mana regeneration");
        }
        ctx.Schedule(SimTime.FromSeconds(TickSeconds), Tick, "Mana regeneration");
    }
}
