namespace FellowshipSim.Core.Heroes.Xavian.Talents;

public partial class GrandHalo : Talent
{
    public const double BonusSeconds = 6.0;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var halo = ((Xavian)hero).ShiningHalo;
        halo.AddDamageMultiplier(Tuned.DamageIncreaseMultiplier);
        halo.BonusDurationSeconds += Tuned.BonusSeconds;
    }
}
