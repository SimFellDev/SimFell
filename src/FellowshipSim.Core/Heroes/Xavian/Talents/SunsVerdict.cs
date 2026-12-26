using FellowshipSim.Core.Heroes.Xavian.Abilities;

namespace FellowshipSim.Core.Heroes.Xavian.Talents;

public partial class SunsVerdict : Talent
{
    public static readonly ProcKey ProcKey = ProcKey.Of("suns_verdict");
    public const int BuffEffectId = 2648;
    public const int BeamEffectId = 2647;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(TalentName, BuffEffectId,
        t.Of<Tuning>().BuffDuration, t.Of<Tuning>().StackCap));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var xavian = (Xavian)hero;
        var beams = new SunBeams(xavian);
        void Roll(SimulationContext ctx)
        {
            if (ctx.Outcomes.RollProc(ProcKey, Tuned.ProcChance, ctx)) hero.Auras.Apply(Buff, ctx.CurrentTime);
        }
        xavian.BrilliantFlash.Flashed += (ctx, _) => Roll(ctx);
        xavian.GetAbility<BrilliantFlare>()!.Flared += Roll;
        xavian.GetAbility<SunStrike>()!.Striking += (ctx, target) =>
        {
            if (!hero.Auras.HasAura(Buff, ctx.CurrentTime)) return;
            hero.Auras.ConsumeStack(Buff, ctx.CurrentTime);
            hero.CooldownOf(hero.GetAbility<BlindingSlash>()!).ResetAll();
            beams.Strike(ctx, target);
        };
    }

    private sealed class SunBeams : Ability
    {
        public SunBeams(Xavian owner) : base(owner, LogIds.Effect(BeamEffectId), "Sun Beams")
        {
            var tuned = Tunings.Of<Tuning>();
            BaseCoefficient = tuned.SingleTargetFillerMeleeTalentAoeProcBuffAoeDamageStrengthCoefficient;
            AoeTargetThreshold = tuned.SingleTargetFillerMeleeTalentAoeProcBuffAoeDamageScalingTargetCountThreshold;
        }

        public void Strike(SimulationContext ctx, EnemyTarget target)
        {
            var enemies = Abilities.XavianAbility.Area(ctx, target);
            DealAoeDamage(ctx, enemies);
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
