namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

/// <summary>
/// Talent 659: "Each tick of Flutterfly Healing has a chance to make your next Nettlebolt cast 3 Nettlebolts at once.
/// Nettlebolt has +20% increased critical strike chance. (2.0 PPM)" The roll is ability 1049's: 2 procs a minute times
/// (1 + Haste). The proc is effect 1419, used up by the next Nettlebolt, whose two more bolts follow 0.03 s apart.
/// </summary>
public partial class SproutingNettles : Talent
{
    public const string ProcKey = "sprouting_nettles";
    public const int BuffEffectId = 1419;

    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId) with { IsProc = true };

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var sylvie = (Sylvie)hero;
        var ppm = new RealPpm(ProcKey, Constants.PPM);
        sylvie.Nettlebolt.CritChanceBonus += Constants.AdditionalCrit;
        sylvie.FlutterflyHealed += (ctx, _, done) =>
        {
            if (done.IsPeriodic && ppm.Roll(hero, ctx)) hero.Auras.Apply(Buff, ctx.CurrentTime);
        };
        sylvie.Nettlebolt.BoltsOfCast = ctx =>
        {
            if (!hero.Auras.HasAura(Buff, ctx.CurrentTime)) return 1;
            hero.Auras.Remove(Buff, ctx.CurrentTime);
            return 1 + Constants.AdditionalProjectiles;
        };
    }
}
