using FellowshipSim.Core.Heroes.Mara.Abilities;

namespace FellowshipSim.Core.Heroes.Mara.Talents;

public partial class SeethingBurst : Talent
{
    public const int DamageEffectId = 3144;
    public static readonly ProcKey ProcKey = ProcKey.Of("seething_burst");

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var mara = (Mara)hero;
        var burst = new Burst(mara);
        mara.PoisonDamageIds.Add(burst.DamageLogId);
        mara.SeethingPoison.Ticked += (ctx, target) =>
        {
            if (ctx.Outcomes.RollProc(ProcKey, Tuned.AoeDamageProcChance, ctx, target)) burst.DealAoeDamage(ctx, ctx.ActiveEnemies);
        };
    }

    private sealed class Burst : MaraAbility
    {
        public Burst(Mara owner) : base(owner, LogIds.Effect(DamageEffectId), TalentName)
        {
            var tuned = Tunings.Of<Tuning>();
            BaseCoefficient = tuned.AoeDamageAgilityCoefficient;
            AoeTargetThreshold = tuned.AoeDamageNumTargetsDamageFalloffThreshold;
            HasCreepingDeath = true;
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
