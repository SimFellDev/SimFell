using FellowshipSim.Core.Heroes.Tariq.Abilities;

namespace FellowshipSim.Core.Heroes.Tariq.Talents;

public partial class RideTheLightning : Talent
{
    public static readonly AuraDef HasteBuff = AuraDef.Tuned(t => AuraDef.Internal("Ride the Lightning", t.Of<ThunderCall.Tuning>().AbilityDuration,
        modifiers: StatModifier.Add(StatType.Haste, t.Of<Tuning>().ChargedBuffTalentAddedHaste)));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero is not Tariq tariq) return;
        var thunderCallSeconds = hero.Tunings.Of<ThunderCall.Tuning>().AbilityDuration;
        var ragingTempestSeconds = hero.Tunings.Of<RagingTempest.Tuning>().BuffSeconds;
        var hasteBuff = hero.Tunings.Aura(HasteBuff);
        var furyPerTick = Tuned.RageIncreaseRagePerTick * tariq.Tuned.HeroMaxResources;
        PeriodicEffect? ticks = null;
        hero.OnCastCompleted += (ability, _, now) =>
        {
            var seconds = ability switch
            {
                ThunderCall => thunderCallSeconds,
                RagingTempest => ragingTempestSeconds,
                _ => 0.0,
            };
            if (seconds <= 0 || hero.SimContext is not { } ctx) return;
            ticks?.Stop(ctx);
            hero.Auras.Apply(hasteBuff.WithDuration(seconds), now);
            var period = Tuned.RageIncreaseTickInterval / (1.0 + hero.GetHaste(now));
            ticks = PeriodicEffect.Begin(ctx, TalentName, seconds, period, tickOnStart: false, partialFinalTick: false,
                onTick: (c, _) =>
                {
                    if (tariq.IsCharged(c.CurrentTime)) tariq.GainFury(furyPerTick, c);
                });
        };
    }
}
