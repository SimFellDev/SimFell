using FellowshipSim.Core.Heroes.Rime;

namespace FellowshipSim.Engine.Replay;

public static class ClassTuningHistory
{
    public sealed record Change(Type HeroType, DateTime From, double Before);

    public static readonly Change[] All =
    [
        new(typeof(Rime), new DateTime(2026, 8, 27, 0, 0, 0, DateTimeKind.Utc), Before: 1.0),
    ];

    public static void Apply(Hero hero, DateTime? fightDate)
    {
        if (fightDate == null) return;
        var change = All.Where(c => c.HeroType == hero.GetType() && fightDate < c.From).MinBy(c => c.From);
        if (change != null) hero.ClassDamageTuning = change.Before;
    }
}
