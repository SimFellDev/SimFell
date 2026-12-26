using FellowshipSim.Core.Overrides;

namespace FellowshipSim.Core.Heroes.Tariq.Abilities;

public partial class RagingCurrents : TariqAbility
{
    public const int AbilityId = 1230;
    public const string AbilityName = "Raging Currents";
    public const double Coefficient = 1.54;
    public const int DamageEffectId = 1767;
    public const double PeriodSeconds = 1.0;

    public sealed partial class Tuning : RecordTuning;

    public Tuning Tuned => field ??= Tunings.Of<Tuning>();

    public RagingCurrents(Tariq owner) : base(owner, AbilityId, AbilityName)
    {
        BaseCoefficient = Coefficient;
        DamageLogId = LogIds.Effect(DamageEffectId);
    }

    public void Strike(SimulationContext ctx)
    {
        var enemies = ctx.ActiveEnemies;
        var target = ctx.Outcomes.ChooseTarget(DamageLogId, enemies, ctx);
        if (target == null) return;
        DealDamage(ctx, target, extraCritChance: Tariq.LightningCritChance, onLanded: (c, dealt) =>
        {
            if (dealt > 0 && Owner.Auras.HasAura(RagingTempest.Buff, c.CurrentTime)) Owner.Auras.Apply(RagingTempest.Buff, c.CurrentTime);
        });
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target) => Strike(ctx);
}
