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

namespace FellowshipSim.Core.Customization.ProtectiveEnchants;

public partial class TheWolf : ProtectiveEnchant
{
    public const int BuffEffectId = 2857;

    public const double BigIncomingDamageMultiplier = 0.85;

    public const double MediumIncomingDamageMultiplier = 0.88;

    public const double SmallIncomingDamageMultiplier = 0.9;

    public const double XSmallIncomingDamageMultiplier = 0.94;

    public static double? MultiplierOf(int heroId) => heroId switch
    {
        Meiko.HeroId or Rime.HeroId => BigIncomingDamageMultiplier,
        Mara.HeroId or Ardeos.HeroId or Gunde.HeroId or Tariq.HeroId => MediumIncomingDamageMultiplier,
        Helena.HeroId or Xavian.HeroId or Elarion.HeroId or Vigour.HeroId or Sylvie.HeroId => SmallIncomingDamageMultiplier,
        Aeona.HeroId => XSmallIncomingDamageMultiplier,
        _ => null,
    };

    public static AuraDef? BuffOf(int heroId) => MultiplierOf(heroId) is { } multiplier
        ? AuraDef.Effect("The Wolf's Guile", BuffEffectId, ProtectiveEnchantDuration,
            modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, multiplier))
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
