using FellowshipSim.Core.Heroes.Aeona.Abilities;
using FellowshipSim.Core.Heroes.Gunde.Abilities;
using FellowshipSim.Core.Heroes.Helena.Abilities;
using FellowshipSim.Core.Heroes.Mara.Abilities;
using FellowshipSim.Core.Heroes.Meiko.Abilities;
using FellowshipSim.Core.Heroes.Rime.Abilities;
using FellowshipSim.Core.Heroes.Sylvie.Abilities;
using FellowshipSim.Core.Heroes.Vigour.Abilities;
using FellowshipSim.Core.Heroes.Xavian.Abilities;

namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public partial class TheTower : ProtectiveEnchant
{
    public const double IncreasedDurationInSeconds = 4.0;

    public const double ReducedCooldownInSeconds = 3.0;

    public const double AeonaReducedCooldownInSeconds = 5.0;

    public const double SylvieReducedCooldownInSeconds = 6.0;

    public const double VigourReducedCooldownInSeconds = 6.0;

    public const double DispelReducedCooldownInSeconds = 1.0;

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<ShadowWard>() is { } shadowWard) shadowWard.BonusDurationSeconds += Tuned.IncreasedDurationInSeconds;
        if (hero.GetAbility<FrostWard>() is { } frostWard) frostWard.BonusDurationSeconds += Tuned.IncreasedDurationInSeconds;
        if (hero.GetAbility<RecklessAbandon>() is { } recklessAbandon) recklessAbandon.BonusDurationSeconds += Tuned.IncreasedDurationInSeconds;
        foreach (var ability in hero.Abilities) ability.AddCooldownPostAdditive(-ReducedCooldownSeconds(ability));
    }

    private double ReducedCooldownSeconds(Ability ability) => ability switch
    {
        UnfoldingDoom => Tuned.AeonaReducedCooldownInSeconds,
        IronleafWard => Tuned.SylvieReducedCooldownInSeconds,
        LightshapersWard => Tuned.VigourReducedCooldownInSeconds,
        ShieldsUp or StoneShield or ShiningHalo => Tuned.ReducedCooldownInSeconds,
        RevertMagic or CureAilment or RemoveMagic => Tuned.DispelReducedCooldownInSeconds,
        _ => 0.0,
    };
}
