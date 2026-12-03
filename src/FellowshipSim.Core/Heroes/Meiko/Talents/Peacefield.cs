using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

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
            if (done.Raw <= 0) return;
            double perTick = Constants.PercentageOfTotalHeal * done.Raw * Constants.TickInterval / TalentDuration;
            PeriodicEffect.BeginHasted(ctx, hero, TalentName, TalentDuration, Constants.TickInterval, tickOnStart: false, partialFinalTick: true,
                onTick: (c, fraction) => hot.HealAmount(c, c.HeroMember, perTick * fraction, periodic: true));
        };
    }

    public sealed class Hot(Hero owner) : Ability(owner, LogIds.Effect(HotEffectId), TalentName)
    {
        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
