namespace FellowshipSim.Core.Heroes.Vigour.Talents;

public partial class BeaconInTheDark : Talent
{
    public static readonly ProcKey ProcKey = ProcKey.Of("beacon_in_the_dark");
    public const int BuffEffectId = 1307;
    public static readonly AuraDef Buff = AuraDef.Effect(TalentName, BuffEffectId) with { IsProc = true };

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var vigour = (Vigour)hero;
        void Roll(SimulationContext ctx)
        {
            if (!ctx.Outcomes.RollProc(ProcKey, Constants.ProcChance, ctx)) return;
            hero.Auras.Apply(Buff, ctx.CurrentTime);
            hero.CooldownOf(vigour.RadiantBlast).ResetAll();
        }
        vigour.Dawnflare.Cast += Roll;
        vigour.RadiantBlast.Blasted += Roll;
        hero.OnCastResolving += cast =>
        {
            if (cast.Ability != vigour.RadiantBlast || !hero.Auras.HasAura(Buff, cast.Time)) return;
            hero.Auras.Remove(Buff, cast.Time);
            vigour.RadiantBlast.NextCastCritBonus = Constants.CritChanceOverride;
        };
    }
}
