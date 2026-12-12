using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Heroes.Rime.Talents;

public partial class SoulfrostTorrent : Talent
{
    public const int EffectId = 1373;

    public const double DamageScaleBase = 1.0;

    public static double TickDamageScale(Hero hero, SimTime now) => DamageScaleBase + hero.CritChance(now);
    public static readonly ProcKey ProcKey = ProcKey.Of("soulfrost_torrent");

    public static readonly AuraDef Buff = AuraDef.Effect("Soulfrost Torrent", EffectId, Constants.BuffDuration) with { IsProc = true };

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var rime = (Rime)hero;
        var rppm = new RealPpm(ProcKey, Constants.Ppm);
        hero.OnCastCompleted += (_, _, now) =>
        {
            if (hero.SimContext is { } ctx && !rime.Auras.HasAura(Buff, now)
                && rppm.Roll(hero, ctx))
            {
                rime.Auras.Apply(Buff, now);
            }
        };
    }
}
