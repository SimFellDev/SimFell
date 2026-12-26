using FellowshipSim.Core.Heroes.Rime.Talents;

namespace FellowshipSim.Core.Heroes.Rime.Abilities;

public partial class FlightOfTheNavir : RimeAbility
{
    public const int BuffEffectId = 2446;
    public const int SwallowCount = 5;
    public const int SwallowDamageEffectId = 1365;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect("Flight of the Navir", BuffEffectId, t.Of<Tuning>().AoeDuration));

    public CirclingSwallows Swallows { get; }

    public FlightOfTheNavir(Rime owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        BaseCoefficient = Tunings.Of<Tuning>().AoeDamageIntellectCoefficient;
        SetCooldown(AbilityCooldown);
        Swallows = new CirclingSwallows(owner);
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        var hero = Rime;
        hero.Auras.Apply(Buff, ctx.CurrentTime);
        TriggerCooldown(ctx);
    }

    public void CommandSwallows(SimulationContext ctx, EnemyTarget target)
    {
        if (!Rime.Auras.HasAura(Buff, ctx.CurrentTime) || target == null) return;
        var available = Swallows.Available;
        for (var i = 0; i < available; i++) Swallows.Send(ctx, target);
    }

    public void CommandSwallow(SimulationContext ctx)
    {
        if (!Rime.Auras.HasAura(Buff, ctx.CurrentTime) || Swallows.Available == 0) return;
        var enemy = ctx.Outcomes.ChooseTarget(Swallows.DamageLogId, ctx.ActiveEnemies, ctx);
        if (enemy != null) Swallows.Send(ctx, enemy);
    }

    public void ResetState() => Swallows.ResetState();

    public sealed class CirclingSwallows(Rime owner)
        : FrostSwallows(owner, LogIds.Effect(SwallowDamageEffectId), owner.Tunings.Of<FlightOfTheNavir.Tuning>().AoeDamageIntellectCoefficient)
    {
        private readonly FlightOfTheNavir.Tuning _flight = owner.Tunings.Of<FlightOfTheNavir.Tuning>();

        private int _inFlight;

        public int Available => Math.Max(0, _flight.SwallowCount - _inFlight);

        public bool Send(SimulationContext ctx, EnemyTarget target)
        {
            if (Available == 0) return false;
            _inFlight++;
            DealDamage(ctx, target, onLanded: (_, _) => _inFlight = Math.Max(0, _inFlight - 1));
            return true;
        }

        public void ResetState() => _inFlight = 0;
    }
}
