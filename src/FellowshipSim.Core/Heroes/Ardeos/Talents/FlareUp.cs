using FellowshipSim.Core.Heroes.Ardeos.Abilities;

namespace FellowshipSim.Core.Heroes.Ardeos.Talents;

public partial class FlareUp : Talent
{
    public const int DamageEffectId = 1810;
    public const string DamageName = "Flare Up";
    private static readonly TallyName DamageTallyName = TallyName.Of(DamageName);

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var ardeos = (Ardeos)hero;
        var wave = ardeos.GetAbility<InfernalWave>();
        var searing = ardeos.GetAbility<SearingBlaze>()?.Dot;
        if (wave == null || searing == null) return;
        wave.Hit += (in DamageContext hit) =>
        {
            if (hit.SimContext is not { } ctx || hit.Amount <= 0) return;
            var burning = ctx.ActiveEnemies.Where(e => ardeos.Dots.Has(e, searing)).ToList();
            var struck = ctx.Outcomes.SelectTargets(LogIds.Effect(DamageEffectId), burning, ctx);
            if (struck.Count == 0) return;
            var falloff = struck.Count > Constants.TargetCountThreshhold ? Math.Sqrt((double)Constants.TargetCountThreshhold / struck.Count) : 1.0;
            var damage = hit.Amount * Constants.DamageFraction * falloff;
            foreach (var enemy in struck)
            {
                ctx.ApplyDamage(hero, enemy, damage, LogIds.Effect(DamageEffectId), DamageTallyName, canCrit: false, 0.0, 1.0);
            }
        };
    }
}
