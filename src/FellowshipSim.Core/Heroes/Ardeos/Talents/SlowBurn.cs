using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Core.Heroes.Ardeos.Talents;

public partial class SlowBurn : Talent
{
    public const double ExtensionOverDurationSeconds = 3.0;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var ardeos = (Ardeos)hero;
        var fireBall = ardeos.GetAbility<FireBall>();
        var engulfing = ardeos.GetAbility<EngulfingFlames>()?.Dot;
        var searing = ardeos.GetAbility<SearingBlaze>()?.Dot;
        if (fireBall == null) return;
        var burn = fireBall.Dot;
        double perTick = ExtensionOverDurationSeconds * burn.BasePeriod / burn.Duration;
        burn.Ticked += (ctx, dot, fraction) =>
        {
            double seconds = perTick;
            var on = ardeos.Dots.On(dot.Target);
            for (int i = 0; i < on.Count; i++)
            {
                var other = on[i];
                if (other.Effect == engulfing || other.Effect == searing) ardeos.Dots.Extend(ctx, other, seconds, maxRemainingSeconds: other.FullDurationSeconds);
            }
        };
    }
}
