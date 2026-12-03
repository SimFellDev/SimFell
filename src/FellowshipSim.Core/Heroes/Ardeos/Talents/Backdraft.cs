using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Core.Heroes.Ardeos.Talents;

public partial class Backdraft : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var ardeos = (Ardeos)hero;
        var searing = ardeos.GetAbility<SearingBlaze>()?.Dot;
        if (searing == null) return;
        hero.OnCastCompleted += (ability, _, _) =>
        {
            if (ability is not Detonate || hero.SimContext is not { } ctx) return;
            foreach (var dot in ardeos.Dots.Active.Where(d => d.Effect == searing).ToList())
            {
                ardeos.Dots.Extend(ctx, dot, Constants.ExtendsInstantSingleTargetDotDurationExtension, maxRemainingSeconds: dot.FullDurationSeconds);
            }
        };
    }
}
