using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Core.Heroes.Rime.Abilities;

public partial class TalonStrike : GlacialBlast
{
    public const double Coefficient = 4.096;

    public TalonStrike(Rime owner) : base(owner, AbilityId, AbilityName)
    {
        BaseCoefficient = Coefficient;
    }

    public override SimTime GetAdjustedCastTime(SimTime now = default) => SimTime.Zero;

    protected override bool MeetsRequirements(bool explain, out CastRefusal refusal)
    {
        if (!Rime.HasIcyTalons)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs Icy Talons" : null);
            return false;
        }
        if (Rime.WinterOrbs < 1 && !GlacialAssaultReady)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs a Winter Orb" : null);
            return false;
        }
        refusal = default;
        return true;
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var hero = Rime;
        var assault = GlacialAssaultReady;
        var spikes = assault ? hero.Tuned.MaxWinterOrbs : Math.Max(1, hero.WinterOrbs);
        var multiplier = 1.0;
        if (assault)
        {
            multiplier = ConsumeGlacialAssault(ctx);
            hero.NotifyResourceSpent(Rime.WinterOrbsResource, spikes, ctx.CurrentTime);
        }
        else
        {
            hero.SpendWinterOrbs(spikes, ctx);
        }

        for (var i = 0; i < spikes; i++)
        {
            DealDamage(ctx, target, damageMultiplier: multiplier, onLanded: assault ? (c, dealt) => Explode(c, target, dealt) : null);
        }
    }
}
