using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Core.Heroes.Gunde.Talents;

public partial class CrimsonStrikes : Talent
{
    public const string LogName = "Crimson Strikes";
    public const int EffectId = 3224;

    public static readonly AuraDef Buff = AuraDef.Effect(LogName, EffectId) with { Duration = SimTime.Infinite };

    public override string Name => LogName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var gunde = (Gunde)hero;
        gunde.GetAbility<BloodArc>()!.Arced += (ctx, _) => hero.Auras.Apply(Buff, ctx.CurrentTime);
        gunde.RendCastMultipliers.Add((ctx, _) =>
        {
            if (!hero.Auras.HasAura(Buff, ctx.CurrentTime)) return 1.0;
            hero.Auras.Remove(Buff, ctx.CurrentTime);
            return Constants.DashAttackTalentDamageMultiplier;
        });
        gunde.RendPulse += (ctx, _) => hero.Auras.Remove(Buff, ctx.CurrentTime);
    }
}
