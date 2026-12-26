namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public partial class FluttercallRestoreLife : SylvieAbility
{
    public const int PollinatingEffectId = 1450;
    public const int HotEffectId = 1448;

    public const int PinkFlutterfliesBeckoned = 2;

    public static readonly AuraDef Pollinating = AuraDef.Tuned(t => AuraDef.Effect("Fluttercall: Restore Life - Pollinating", PollinatingEffectId,
        t.Of<Tuning>().ChargeUpDuration));

    public static readonly AuraDef Hot = AuraDef.Tuned(t => AuraDef.Effect(AbilityName, HotEffectId,
        t.Of<Talents.TrailingRestoration.Tuning>().PinkButterflyDoubleHotDuration));

    public double HotSeconds { get; set; }

    public double DirectCritChance { get; set; }

    public List<Func<PartyMember, SimTime, double>> HotMultipliers { get; } = new();

    private readonly Dictionary<PartyMember, PeriodicEffect> _hots = new();
    private readonly AuraDef _pollinating;
    private readonly AuraDef _hot;

    public FluttercallRestoreLife(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ManaCost = Tunings.Of<Tuning>().AbilityCost;
        HotSeconds = Tunings.Of<Talents.TrailingRestoration.Tuning>().PinkButterflyDoubleHotDuration;
        _pollinating = Tunings.Aura(Pollinating);
        _hot = Tunings.Aura(Hot);
        TargetKind = AbilityTargetKind.LivingMember;
    }

    public bool HasHot(PartyMember member) => _hots.TryGetValue(member, out var hot) && hot.IsActive;
    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        var member = CastTargetMember(ctx);
        var wait = Tuned.ChargeUpDuration / (1.0 + Owner.GetHaste(ctx.CurrentTime));
        Sylvie.FluttercallHeal.Beckon(ctx, Tuned.PinkFlutterfliesBeckoned, wait);
        member.Actor.Auras.Apply(_pollinating.WithDuration(wait), ctx.CurrentTime);
        ctx.Schedule(SimTime.FromSeconds(wait), c => Land(c, member), AbilityName);
    }

    private void Land(SimulationContext ctx, PartyMember member)
    {
        var crit = CritChanceBonus;
        CritChanceBonus += DirectCritChance;
        FlutterflyHeal(ctx, member, Tuned.FlashHealIntellectCoefficient, periodic: false, Id);
        CritChanceBonus = crit;

        if (_hots.TryGetValue(member, out var old) && old.IsActive) old.Stop(ctx);
        _hots[member] = PeriodicEffect.BeginHasted(ctx, Owner, AbilityName, HotSeconds, Tuned.HotTickPeriod, tickOnStart: false,
            partialFinalTick: true, onTick: (c, fraction) =>
            {
                var factor = fraction;
                for (var i = 0; i < HotMultipliers.Count; i++) factor *= HotMultipliers[i](member, c.CurrentTime);
                FlutterflyHeal(c, member, Tuned.HotIntellectCoefficientPerTick * factor, periodic: true, LogIds.Effect(HotEffectId));
            });
        member.Actor.Auras.Apply(_hot.WithDuration(HotSeconds), ctx.CurrentTime);
    }

    internal void ResetState() => _hots.Clear();
}
