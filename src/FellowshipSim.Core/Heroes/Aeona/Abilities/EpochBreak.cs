namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

public partial class EpochBreak : AeonaAbility
{
    public const int BuffEffectId = 2612;
    public const int MemberEffectId = 2613;
    public const double PausedDeferredFateShare = 0.5;

    public static readonly AuraDef Buff = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, BuffEffectId, t.Of<Tuning>().AbilityDuration));
    public static readonly AuraDef MemberBuff = AuraDef.Tuned(t => AuraDef.Effect("Epoch Break: Paused", MemberEffectId, t.Of<Tuning>().AbilityDuration));

    private double _gathered;
    private bool _gathering;
    private readonly List<PartyMember> _paused = new();
    private readonly Dictionary<PartyMember, double> _held = new();
    private SimulationContext? _bound;
    private int _cast;

    public EpochBreak(Aeona owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        owner.DeferredFate.ShareOverride = (member, now) =>
            member.Actor.Auras.HasAura(MemberBuff, now) ? Tuned.PausedDeferredFateShare : null;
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
        var hero = Aeona;
        hero.Resources.Consume(Hero.SpiritPoints, Math.Min(hero.SpiritAbilityCost, hero.ResourceAmount(Hero.SpiritPoints)));
        hero.ActivateSpiritOfHeroism(ctx);
        Bind(ctx);
        _gathered = 0.0;
        _paused.Clear();
        _held.Clear();
        var now = ctx.CurrentTime;
        var applied = hero.Auras.Apply(Buff, now);
        foreach (var member in ctx.Party)
        {
            if (member.Health.IsDead) continue;
            member.Actor.Auras.Apply(MemberBuff, now);
            _paused.Add(member);
        }
        _gathering = true;
        var cast = ++_cast;
        ctx.ScheduleAt(applied.ExpiresAt, c =>
        {
            if (cast != _cast) return;
            Release(c);
        }, AbilityName);
    }

    private void Bind(SimulationContext ctx)
    {
        if (_bound == ctx) return;
        _bound = ctx;
        _gathered = 0.0;
        _gathering = false;
        foreach (var member in ctx.Party)
        {
            member.HealingTaken += (_, done, source, ability, c) =>
            {
                if (c == _bound && _gathering && source == Owner && ability != this) _gathered += done.Raw;
            };
            member.HitReductions += (m, amount, c) =>
            {
                if (c != _bound || !_gathering || !_paused.Contains(m)) return 0.0;
                _held[m] = _held.GetValueOrDefault(m) + amount;
                return amount;
            };
        }
    }

    private void Release(SimulationContext ctx)
    {
        _gathering = false;
        foreach (var (member, held) in _held)
        {
            if (!member.Health.IsDead) member.Health.Lose(held, ctx, new DeathCause(TallyName, Id));
        }
        _held.Clear();
        var amount = _gathered * Tuned.GatheredHealingToOutgoingHealingMultiplier;
        if (amount <= 0) return;
        var healed = Owner.FollowsLog
            ? ctx.Outcomes.SelectMembers(Id, ctx.Party, ctx.Party.Count, ctx)
            : _paused;
        foreach (var member in healed)
        {
            if (!member.Health.IsDead) HealAmount(ctx, member, amount);
        }
    }
}
