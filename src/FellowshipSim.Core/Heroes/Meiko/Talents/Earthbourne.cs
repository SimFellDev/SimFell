using FellowshipSim.Core.Heroes.Meiko.Abilities;

namespace FellowshipSim.Core.Heroes.Meiko.Talents;

/// <summary>
/// Talent 103: "Each cast of Shatter Earth reduces the cooldown of Twin Souls: Bulwark by 20%." Each cast takes
/// <see cref="Constants.CooldownReductionInPercentage"/> of Twin Souls: Bulwark's whole cooldown off the cooldown left (tuning
/// <c>CooldownReduction.TauntTotem.CooldownReductionInPercentage</c> 0.2 of talent 103). Combat logs (7Zmfx9gq6HjvThzc fight
/// 2): Twin Souls: Bulwark at 14.33 s and again at 87.86 s, with Shatter Earth at 16.96, 54.16 and 86.49 s; 20% of the
/// cooldown left would hold it to 127.7 s.
/// </summary>
public partial class Earthbourne : Talent
{
    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        if (hero.GetAbility<ShatterEarth>() is not { } shatterEarth || hero.GetAbility<TwinSoulsBulwark>() is not { } bulwark) return;
        shatterEarth.Slammed += (ctx, _) => hero.ReduceCooldown(bulwark.Name,
            SimTime.FromSeconds(TwinSoulsBulwark.AbilityCooldown * Constants.CooldownReductionInPercentage), ctx.CurrentTime);
    }
}
