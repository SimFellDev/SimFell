using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace FellowshipSim.Core.Engine;

public sealed class FightGuard
{
    public const int MostEventsAtOnce = 100_000;

    private const int EventsBetweenReadings = 1 << 10;

    private const double LongestSeconds = 10, LongestBrowserSeconds = 60;

    private SimTime _time;
    private int _events;
    private int _untilReading;
    private long _began;

    internal TimeSpan LongestFight { get; set; } = TimeSpan.FromSeconds(OperatingSystem.IsBrowser() ? LongestBrowserSeconds : LongestSeconds);

    internal FightGuard(Hero hero)
    {
        hero.OnResourceGained += (_, _, _, ctx) => Count(ctx.CurrentTime);
        hero.OnResourceOverflow += (_, _, now) => Count(now);
        hero.OnResourceSpent += (_, _, now) => Count(now);
        hero.OnCastResolving += _ => Count(_time);
        hero.OnHealthChanged += (_, ctx) => Count(ctx.CurrentTime);
        hero.Auras.OnGained += (_, _, now) => Count(now);
        hero.Auras.OnRemoved += (_, now) => Count(now);
    }

    internal void BeginFight()
    {
        _time = SimTime.Zero;
        _events = 0;
        _untilReading = EventsBetweenReadings;
        _began = Stopwatch.GetTimestamp();
    }

    internal void Count(SimTime now)
    {
        if (now != _time)
        {
            _time = now;
            _events = 0;
        }
        if (++_events > MostEventsAtOnce || !RuntimeHelpers.TryEnsureSufficientExecutionStack()) throw new BrokenFightException(BrokenFightException.NoEnd);
        if (--_untilReading > 0) return;
        _untilReading = EventsBetweenReadings;
        if (Stopwatch.GetElapsedTime(_began) > LongestFight) throw new BrokenFightException(BrokenFightException.TooLong);
    }

    internal static void CheckDamage(double damage)
    {
        if (!double.IsFinite(damage)) throw new BrokenFightException(BrokenFightException.NoDps);
    }
}
