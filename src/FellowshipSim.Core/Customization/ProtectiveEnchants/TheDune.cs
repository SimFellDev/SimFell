using FellowshipSim.Core.Heroes.Aeona;
using FellowshipSim.Core.Heroes.Elarion;
using FellowshipSim.Core.Heroes.Helena;
using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Meiko;
using FellowshipSim.Core.Heroes.Sylvie;
using FellowshipSim.Core.Heroes.Vigour;
using FellowshipSim.Core.Heroes.Xavian;

namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public partial class TheDune : ProtectiveEnchant
{
    public const int BuffEffectId = 2855;

    public const double MagicalIncomingDamageMultiplier = 0.6;

    public const double HelenaMagicalIncomingDamageMultiplier = 0.75;

    public const double MeikoMagicalIncomingDamageMultiplier = 0.85;

    public const double XavianMagicalIncomingDamageMultiplier = 0.85;

    public const double AeonaMagicalIncomingDamageMultiplier = 0.8;

    public const double VigourSylvieMagicalIncomingDamageMultiplier = 0.5;

    public static double? MultiplierOf(int heroId) => heroId switch
    {
        Helena.HeroId => HelenaMagicalIncomingDamageMultiplier,
        Meiko.HeroId => MeikoMagicalIncomingDamageMultiplier,
        Xavian.HeroId => XavianMagicalIncomingDamageMultiplier,
        Aeona.HeroId => AeonaMagicalIncomingDamageMultiplier,
        Elarion.HeroId or Mara.HeroId => MagicalIncomingDamageMultiplier,
        Vigour.HeroId or Sylvie.HeroId => VigourSylvieMagicalIncomingDamageMultiplier,
        _ => null,
    };

    public static AuraDef? BuffOf(int heroId) => MultiplierOf(heroId) is { } multiplier
        ? AuraDef.Effect("The Dune's Grace", BuffEffectId, modifiers: StatModifier.More(StatType.MagicalIncomingDamageMultiplier, multiplier))
        : null;

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero)
    {
        if (BuffOf(hero.Record.Id) is not { } buff) return;
        hero.Register(buff);
        hero.LoggedSituationalAuras.Add(buff);
    }
}
