namespace FellowshipSim.Core.Heroes.Mara.Talents;

public partial class VenomousDelight : Talent
{
    public static readonly ProcKey ProcKey = ProcKey.Of("venomous_delight");

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var mara = (Mara)hero;
        hero.OnDamageDealt += (in hit) =>
        {
            if (hit.Amount <= 0 || hit.SimContext is not { } ctx || !mara.PoisonDamageIds.Contains(hit.AbilityId)) return;
            if (ctx.Outcomes.RollProc(ProcKey, Constants.Chance, ctx, hit.Target)) mara.GainEnergy(Constants.EnergyAdded, ctx);
        };
    }
}
