using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

/// <summary>
/// Talent 174: "Your Serenity applies Peacefield on you, healing you for 80% of the initial heal's value over 9 seconds."
/// Effect 2256, a heal over time: each Serenity heal that restores health starts one of
/// <see cref="Constants.PercentageOfTotalHeal"/> × the heal's amount over <see cref="TalentDuration"/> s, a tick each
/// <see cref="Constants.TickInterval"/> s divided by Haste, each tick that amount × period / duration (game data:
/// <c>GA_Meiko_Passive_Talent_InstantSelfDefensive_ApplyHot</c> 64 to 804; 2256 is <c>EffectType.Hot</c>). A tick has no
/// crit and no spread. UNVERIFIED: the heal's amount with or without its overheal (taken without), and the crit and the
/// hasted period of a tick (native). Combat logs: 166 heals of 1002256, all in fXyzwGcQkTrLD34R fight 4.
/// </summary>
public partial class Peacefield : Talent
{
    public const int HotEffectId = 2256;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<Serenity>() is not { } serenity) return;
        var hot = new Hot(hero);
        serenity.Healed += (ctx, done) =>
        {
            if (done.Amount <= 0) return;
            double perTick = Constants.PercentageOfTotalHeal * done.Amount * Constants.TickInterval / TalentDuration;
            PeriodicEffect.BeginHasted(ctx, hero, TalentName, TalentDuration, Constants.TickInterval, tickOnStart: false, partialFinalTick: true,
                onTick: (c, fraction) => hot.HealAmount(c, c.HeroMember, perTick * fraction, periodic: true));
        };
    }

    /// <summary>Peacefield's heal, logged as effect 2256.</summary>
    public sealed class Hot(Hero owner) : Ability(owner, LogIds.Effect(HotEffectId), TalentName)
    {
        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
