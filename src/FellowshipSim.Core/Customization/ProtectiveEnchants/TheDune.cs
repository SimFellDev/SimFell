using FellowshipSim.Core.Heroes.Aeona;
using FellowshipSim.Core.Heroes.Ardeos;
using FellowshipSim.Core.Heroes.Elarion;
using FellowshipSim.Core.Heroes.Gunde;
using FellowshipSim.Core.Heroes.Helena;
using FellowshipSim.Core.Heroes.Mara;
using FellowshipSim.Core.Heroes.Meiko;
using FellowshipSim.Core.Heroes.Rime;
using FellowshipSim.Core.Heroes.Sylvie;
using FellowshipSim.Core.Heroes.Tariq;
using FellowshipSim.Core.Heroes.Vigour;
using FellowshipSim.Core.Heroes.Xavian;
using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public partial class TheDune : ProtectiveEnchant
{
    public const int BuffEffectId = 2855;

    public const double MagicalIncomingDamageMultiplier = 0.6;

    public static readonly double HelenaMagicalIncomingDamageMultiplier = 0.75;

    public const double MeikoMagicalIncomingDamageMultiplier = 0.85;

    public const double XavianMagicalIncomingDamageMultiplier = 0.85;

    public const double AeonaMagicalIncomingDamageMultiplier = 0.8;

    public const double VigourSylvieMagicalIncomingDamageMultiplier = 0.5;

    private static double? MultiplierOf(int heroId, Tuning tuned) => heroId switch
    {
        Helena.HeroId => HelenaMagicalIncomingDamageMultiplier,
        Meiko.HeroId => tuned.MeikoMagicalIncomingDamageMultiplier,
        Xavian.HeroId => tuned.XavianMagicalIncomingDamageMultiplier,
        Aeona.HeroId => tuned.AeonaMagicalIncomingDamageMultiplier,
        Elarion.HeroId or Mara.HeroId or Rime.HeroId or Ardeos.HeroId or Gunde.HeroId or Tariq.HeroId => tuned.MagicalIncomingDamageMultiplier,
        Vigour.HeroId or Sylvie.HeroId => tuned.VigourSylvieMagicalIncomingDamageMultiplier,
        _ => null,
    };

    public static AuraDef? BuffOf(int heroId, Tunings? tunings = null) => MultiplierOf(heroId, (tunings ?? Tunings.Default).Of<Tuning>()) is { } multiplier
        ? AuraDef.Effect("The Dune's Grace", BuffEffectId, modifiers: StatModifier.More(StatType.MagicalIncomingDamageMultiplier, multiplier))
        : null;

    public override int Id => ProtectiveEnchantId;
    public override string Name => ProtectiveEnchantName;

    public override void Bind(Hero hero)
    {
        if (BuffOf(hero.Record.Id, Tunings) is not { } buff) return;
        hero.Register(buff);
        if (TriggerAbilityIdOf(hero.Record.Id) is { } triggerId && TriggerAuraWatch.Bind(hero, triggerId, buff)) return;
        hero.LoggedSituationalAuras.Add(buff);
    }
}
