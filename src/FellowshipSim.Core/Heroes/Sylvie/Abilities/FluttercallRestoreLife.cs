namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public partial class FluttercallRestoreLife : SylvieAbility
{
    public const int PollinatingEffectId = 1450;
    public const int HotEffectId = 1448;

    public const int PinkFlutterfliesBeckoned = 2;

    public static readonly AuraDef Pollinating = AuraDef.Effect("Fluttercall: Restore Life - Pollinating", PollinatingEffectId, Constants.ChargeUpDuration);
    public const double HotSecondsBase = Talents.TrailingRestoration.Constants.PinkButterflyDoubleHotDuration;

    public static readonly AuraDef Hot = AuraDef.Effect(AbilityName, HotEffectId, HotSecondsBase);

    public double HotSeconds { get; set; } = HotSecondsBase;

    public double DirectCritChance { get; set; }

    public List<Func<PartyMember, SimTime, double>> HotMultipliers { get; } = new();

    private readonly Dictionary<PartyMember, PeriodicEffect> _hots = new();

    public FluttercallRestoreLife(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ManaCost = AbilityCost;
        TargetKind = AbilityTargetKind.LivingMember;
    }

    public bool HasHot(PartyMember member) => _hots.TryGetValue(member, out var hot) && hot.IsActive;
    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        var member = CastTargetMember(ctx);
        double wait = Constants.ChargeUpDuration / (1.0 + Owner.GetHaste(ctx.CurrentTime));
        Sylvie.FluttercallHeal.Beckon(ctx, PinkFlutterfliesBeckoned, wait);
        member.Actor.Auras.Apply(Pollinating.WithDuration(wait), ctx.CurrentTime);
        ctx.Schedule(SimTime.FromSeconds(wait), c => Land(c, member), AbilityName);
    }

    private void Land(SimulationContext ctx, PartyMember member)
    {
        double crit = CritChanceBonus;
        CritChanceBonus += DirectCritChance;
        FlutterflyHeal(ctx, member, Constants.FlashHealIntellectCoefficient, periodic: false, Id);
        CritChanceBonus = crit;

        if (_hots.TryGetValue(member, out var old) && old.IsActive) old.Stop(ctx);
        _hots[member] = PeriodicEffect.BeginHasted(ctx, Owner, AbilityName, HotSeconds, Constants.HotTickPeriod, tickOnStart: false,
            partialFinalTick: true, onTick: (c, fraction) =>
            {
                double factor = fraction;
                for (int i = 0; i < HotMultipliers.Count; i++) factor *= HotMultipliers[i](member, c.CurrentTime);
                FlutterflyHeal(c, member, Constants.HotIntellectCoefficientPerTick * factor, periodic: true, LogIds.Effect(HotEffectId));
            });
        member.Actor.Auras.Apply(Hot.WithDuration(HotSeconds), ctx.CurrentTime);
    }

    internal void ResetState() => _hots.Clear();
}
