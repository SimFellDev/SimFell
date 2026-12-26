using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Core.Heroes.Rime.Abilities;

public partial class ColdSnap : RimeAbility
{
    public ColdSnap(Rime owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        TargetedOffensive = true;
        BaseCoefficient = Tunings.Of<Tuning>().DamageIntellectCoefficient;
        SetCooldown(AbilityCooldown, AbilityCharges, scalesWithHaste: true);
    }

    private FlightOfTheNavir? _flightOfTheNavir;

    public override void Connect() => _flightOfTheNavir = Rime.GetAbility<FlightOfTheNavir>();

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        if (Rime.Auras.HasAura(NavirsKeeper.Buff, ctx.CurrentTime))
        {
            refusal = default;
            return true;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var hero = Rime;
        if (hero.Auras.HasAura(NavirsKeeper.Buff, ctx.CurrentTime))
        {
            hero.Auras.ConsumeStack(NavirsKeeper.Buff, ctx.CurrentTime);
        }
        else
        {
            TriggerCooldown(ctx);
        }

        hero.GenerateWinterOrbs(Tuned.OrbGain, ctx, target);
        DealDamage(ctx, target);
        _flightOfTheNavir?.CommandSwallows(ctx, target);
    }
}
