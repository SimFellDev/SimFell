namespace FellowshipSim.Core.Customization.CommonAbilities;

public static class CommonAbilities
{
    public static IEnumerable<Ability> For(Hero hero) =>
    [
        new Revive(hero),
        new MajorDispel(hero),
        new Chickenize(hero),
        new MajorInvisibility(hero),
        new RelicTeleport(hero),
        new BloodriteFervor(hero),
        new ConjurePortal(hero),
        new Rejuvenate(hero),
        new RestoreMana(hero),
        new ObsidianSkin(hero),
        new Sanctuary(hero),
        new Anchor(hero),
        new MakingCamp(hero),
        new MountSummon(hero),
    ];
}
