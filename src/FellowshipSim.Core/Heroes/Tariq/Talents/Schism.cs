using FellowshipSim.Core.Heroes.Tariq.Abilities;

namespace FellowshipSim.Core.Heroes.Tariq.Talents;

public partial class Schism : Talent
{
    public static readonly double ProcStep = BadLuckProtection.StepFor(Constants.ProcChance);
    public const int MaxStacks = 2;
    public const int SkullCrusherEffectId = 1746;
    public const int HammerStormEffectId = 1747;
    public static readonly ProcKey SkullCrusherProcKey = ProcKey.Of("schism_skull_crusher");
    public static readonly ProcKey HammerStormProcKey = ProcKey.Of("schism_hammer_storm");
    public static readonly BadLuckProc SkullCrusherProc = new(SkullCrusherProcKey);
    public static readonly BadLuckProc HammerStormProc = new(HammerStormProcKey);

    public static readonly AuraDef SkullCrusherBuff = AuraDef.Effect("Schism - Skull Crusher", SkullCrusherEffectId, maxStacks: MaxStacks) with { IsProc = true };
    public static readonly AuraDef HammerStormBuff = AuraDef.Effect("Schism - Hammer Storm", HammerStormEffectId, maxStacks: MaxStacks) with { IsProc = true };

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.OnCastResolving += cast =>
        {
            var buff = cast.Ability switch
            {
                SkullCrusher => SkullCrusherBuff,
                HammerStorm => HammerStormBuff,
                _ => null,
            };
            if (buff == null || !hero.Auras.HasAura(buff, cast.Time)) return;
            hero.Auras.ConsumeStack(buff, cast.Time);
            cast.DamageMultiplier *= buff == SkullCrusherBuff ? Constants.TalentChanceIncreasedSpenderDamageHeavySingleTargetAttackDamageMultiplier : Constants.TalentChanceIncreasedSpenderDamageAoeAttackDamageMultiplier;
        };
        hero.OnCastCompleted += (ability, _, now) =>
        {
            if (hero.SimContext is not { } ctx) return;
            if (ability is SkullCrusher && hero.RollBadLuckProc(ctx, HammerStormProc, ProcStep)) hero.Auras.Apply(HammerStormBuff, now);
            else if (ability is HammerStorm && hero.RollBadLuckProc(ctx, SkullCrusherProc, ProcStep)) hero.Auras.Apply(SkullCrusherBuff, now);
        };
    }
}
