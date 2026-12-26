using FellowshipSim.Core.Heroes.Mara.Abilities;

namespace FellowshipSim.Core.Heroes.Mara.Talents;

public partial class CorrosiveSpill : Talent
{
    public const int DamageEffectId = 2310;
    public static readonly ProcKey ProcKey = ProcKey.Of("corrosive_spill");

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var mara = (Mara)hero;
        var spill = new Spill(mara);
        mara.PoisonDamageIds.Add(spill.DamageLogId);
        hero.OnResourceSpent += (resource, amount, _) =>
        {
            if (resource != Mara.ComboPoints || mara.SimContext is not { } ctx) return;
            for (var i = 0; i < (int)amount; i++)
            {
                if (!ctx.Outcomes.RollProc(ProcKey, Tuned.Chance, ctx)) continue;
                PeriodicEffect.BeginHasted(ctx, mara, TalentName, Tuned.TalentDuration, Tuned.DebuffTickInterval, tickOnStart: false, partialFinalTick: false,
                    onTick: (c, _) => spill.DealAoeDamage(c, c.ActiveEnemies), damageLogId: spill.DamageLogId);
            }
        };
    }

    private sealed class Spill : MaraAbility
    {
        public Spill(Mara owner) : base(owner, LogIds.Effect(DamageEffectId), TalentName)
        {
            BaseCoefficient = Tunings.Of<Tuning>().DebuffAgilityCoefficient;
            HasCreepingDeath = true;
        }

        public override void Execute(SimulationContext ctx, EnemyTarget target) { }
    }
}
