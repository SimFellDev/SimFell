namespace FellowshipSim.Core.Heroes.Aeona.Abilities;

/// <summary>
/// Ability 1881 (Spirit ability): "Invoke the strands of time to reshape a pivotal moment. Time stops for the next 6 seconds,
/// pausing all allies' health bars. Any Damage and Healing dealt during Epoch Break is stored to be dealt all at once when
/// Epoch Break expires. During Epoch Break, your abilities have no Mana or Chrona costs." Cast 1.5 s (hasted), 100 Spirit
/// Points; grants the healers' Spirit of Heroism. Effect 2612 on Aeona (<see cref="Buff"/>) waives the costs, and effect
/// 2613 goes on every member. Aeona's healing on all members during the 6 s (amount and overhealing) is gathered, and at the
/// end each member with effect 2613 is healed for the whole of it, times row <c>GatheredHealingToOutgoingHealingMultiplier</c>,
/// as effect 2614 under the ability's ID (preset Empty: no crit, no spread). A hit on a member staggers row
/// <c>NewDamageStaggerAdditionFactor</c> of its health amount. Combat logs: at each of the 6 casts of PFtrX9RZJxmv1QfT fight 2
/// and the 10 of 3ZFzwxmn4JaYqR12 fight 1, each member healed 6.01 s after 1002613 takes one equal heal of 1881, 0.98 to 1.0 of
/// Aeona's heals in the 6 s (160,024 each to two members at 231.1 s, of 162,607). Each member's health holds for the 6 s
/// (effect 2613, a Health Override snapshot of row <c>Lisa.PauseResourcesAndPartyHealth.Duration</c>): the health amount of each
/// hit on it waits, and at the end the member loses it before the release heal. UNVERIFIED: the order of the held damage and
/// the release heal (the log's 1881 heals are 98.6% overhealing, 20,870,433 of 21,175,825), and the heals of others in the 6 s.
/// </summary>
public partial class EpochBreak : AeonaAbility
{
    public const int BuffEffectId = 2612;
    public const int MemberEffectId = 2613;

    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, AbilityDuration);
    public static readonly AuraDef MemberBuff = AuraDef.Effect("Epoch Break: Paused", MemberEffectId, AbilityDuration);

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
            member.Actor.Auras.HasAura(MemberBuff, now) ? Constants.NewDamageStaggerAdditionFactor : null;
    }

    protected override bool CanCast(SimulationContext ctx, bool explain, out string? reason)
    {
        double points = Owner.ResourceAmount(Hero.SpiritPoints);
        if (points < Owner.SpiritAbilityCost)
        {
            reason = explain ? $"{Name} needs {Owner.SpiritAbilityCost:0} Spirit Points (have {points:0.#})" : null;
            return false;
        }
        return base.CanCast(ctx, explain, out reason);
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
        int cast = ++_cast;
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
            // The member's health holds: the health amount of a hit (after its Stagger) waits for the release.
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
            if (!member.Health.IsDead) member.Health.Lose(held, ctx);
        }
        _held.Clear();
        double amount = _gathered * Constants.GatheredHealingToOutgoingHealingMultiplier;
        if (amount <= 0) return;
        IReadOnlyList<PartyMember> healed = Owner.FollowsLog
            ? ctx.Outcomes.SelectMembers(Id, ctx.Party, ctx.Party.Count, ctx)
            : _paused;
        foreach (var member in healed)
        {
            if (!member.Health.IsDead) HealAmount(ctx, member, amount);
        }
    }
}
