using FellowshipSim.Core.Heroes.Aeona.Abilities;
using FellowshipSim.Core.Heroes.Helena.Abilities;
using FellowshipSim.Core.Heroes.Mara.Abilities;
using FellowshipSim.Core.Heroes.Meiko.Abilities;
using FellowshipSim.Core.Heroes.Sylvie.Abilities;
using FellowshipSim.Core.Heroes.Vigour.Abilities;
using FellowshipSim.Core.Heroes.Xavian.Abilities;

namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public partial class TheTower : ProtectiveEnchant
{
    public const double ShadowWardBonusSeconds = 4.0;

    public const double ReducedCooldownInSeconds = 3.0;

    public const double AeonaReducedCooldownInSeconds = 5.0;

    public const double SylvieReducedCooldownInSeconds = 6.0;

    public const double VigourReducedCooldownInSeconds = 6.0;

    public const double DispelReducedCooldownInSeconds = 1.0;

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<ShadowWard>() is { } shadowWard) shadowWard.BonusDurationSeconds += ShadowWardBonusSeconds;
        foreach (var ability in hero.Abilities) ability.AddCooldownPostAdditive(-ReducedCooldownSeconds(ability));
    }

    private static double ReducedCooldownSeconds(Ability ability) => ability switch
    {
        UnfoldingDoom => AeonaReducedCooldownInSeconds,
        IronleafWard => SylvieReducedCooldownInSeconds,
        LightshapersWard => VigourReducedCooldownInSeconds,
        ShieldsUp or StoneShield or ShiningHalo => ReducedCooldownInSeconds,
        RevertMagic or CureAilment or RemoveMagic => DispelReducedCooldownInSeconds,
        _ => 0.0,
    };
}
