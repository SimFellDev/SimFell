namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public partial class FluttercallJubilee : SylvieAbility
{
    public const int BuffEffectId = 1439;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, BuffEffectId, t.Of<Tuning>().AbilityDuration));

    public FluttercallJubilee(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out CastRefusal refusal)
    {
        var points = Owner.ResourceAmount(Hero.SpiritPoints);
        if (points < Owner.SpiritAbilityCost)
        {
            refusal = new(CastRefusalKind.Requirement, explain ? $"{Name} needs {Owner.SpiritAbilityCost:0} Spirit Points (have {points:0.#})" : null);
            return false;
        }
        return base.CanCast(ctx, explain, out refusal);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var hero = Sylvie;
        hero.Resources.Consume(Hero.SpiritPoints, Math.Min(hero.SpiritAbilityCost, hero.ResourceAmount(Hero.SpiritPoints)));
        hero.ActivateSpiritOfHeroism(ctx);
        for (var i = 0; i < Tuned.NumOfTurrets; i++) hero.PricklyVine.Spawn(ctx, target);
        var party = ctx.Party;
        for (var i = 0; i < party.Count; i++) if (!party[i].Health.IsDead) party[i].Actor.Auras.Apply(Buff, ctx.CurrentTime);
        PeriodicEffect.Begin(ctx, AbilityName, Tuned.AbilityDuration, Tuned.SyncInterval, tickOnStart: false, partialFinalTick: false, onTick: (c, _) => Even(c));
    }

    public static void Even(SimulationContext ctx)
    {
        var party = ctx.Party;
        var current = 0.0;
        var max = 0.0;
        for (var i = 0; i < party.Count; i++)
        {
            if (party[i].Health.IsDead) continue;
            current += party[i].Health.Current;
            max += party[i].Health.Max;
        }
        if (max <= 0) return;
        var share = current / max;
        for (var i = 0; i < party.Count; i++) if (!party[i].Health.IsDead) party[i].Health.Set(share * party[i].Health.Max, ctx);
    }
}
