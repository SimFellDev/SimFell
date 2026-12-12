namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

public partial class SproutingNettles : Talent
{
    public static readonly ProcKey ProcKey = ProcKey.Of("sprouting_nettles");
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
