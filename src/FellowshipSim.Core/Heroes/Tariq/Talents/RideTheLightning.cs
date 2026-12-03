using FellowshipSim.Core.Heroes.Tariq.Abilities;

namespace FellowshipSim.Core.Heroes.Tariq.Talents;

public partial class RideTheLightning : Talent
{
    public static readonly AuraDef HasteBuff = AuraDef.Internal("Ride the Lightning", ThunderCall.AbilityDuration,
        modifiers: StatModifier.Add(StatType.Haste, Constants.ChargedBuffTalentAddedHaste));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero is not Tariq tariq) return;
        PeriodicEffect? ticks = null;
        hero.OnCastCompleted += (ability, _, now) =>
        {
            double seconds = ability switch
            {
                ThunderCall => ThunderCall.AbilityDuration,
                RagingTempest => RagingTempest.BuffSeconds,
                _ => 0.0,
            };
            if (seconds <= 0 || hero.SimContext is not { } ctx) return;
            ticks?.Stop(ctx);
            hero.Auras.Apply(HasteBuff.WithDuration(seconds), now);
            double period = Constants.RageIncreaseTickInterval / (1.0 + hero.GetHaste(now));
            ticks = PeriodicEffect.Begin(ctx, TalentName, seconds, period, tickOnStart: false, partialFinalTick: false,
                onTick: (c, _) =>
                {
                    if (tariq.IsCharged(c.CurrentTime)) tariq.GainFury(Constants.RageIncreaseRagePerTick * Tariq.Fury.Max, c);
                });
        };
    }
}
