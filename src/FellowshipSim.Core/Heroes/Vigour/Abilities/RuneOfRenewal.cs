namespace FellowshipSim.Core.Heroes.Vigour.Abilities;

public partial class RuneOfRenewal : RuneAbility
{
    public const int BuffEffectId = 1316;

    public const int EchoEffectId = 1328;
    public static int EchoLogId => LogIds.Effect(EchoEffectId);

    public const double EchoShare = 0.35;

    public double DurationSeconds => Constants.GMMCVigorSingleTargetChargedHotDurationC * DurationMultiplier;

    public double DurationMultiplier { get; set; } = 1.0;

    private readonly Dictionary<PartyMember, SimTime> _runes = new();

    private SimulationContext? _fight;

    public double RenewedHealMultiplier { get; set; } = 1.0;

    public List<Func<Ability?, double>> EchoMultipliers { get; } = new();

    public RuneOfRenewal(Vigour owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        CastTime = SimTime.FromSeconds(AbilityCastTime);
        TargetKind = AbilityTargetKind.LivingMember;
    }

    public AuraDef Buff => AuraDef.Effect(AbilityName, BuffEffectId, DurationSeconds, 1, [.. RuneModifiers]);

    public List<StatModifier> RuneModifiers { get; } = new();

    public bool HasRune(PartyMember member, SimTime now) => _fight != null && _runes.TryGetValue(member, out var end) && end > now;

    public double RuneRemains(PartyMember member, SimTime now) => HasRune(member, now) ? (_runes[member] - now).TotalSeconds : 0.0;

    public void Extend(SimulationContext ctx, double seconds)
    {
        var now = ctx.CurrentTime;
        foreach (var member in _runes.Keys.ToList())
        {
            if (_runes[member] <= now) continue;
            var end = _runes[member] + SimTime.FromSeconds(seconds);
            var cap = now + SimTime.FromSeconds(DurationSeconds);
            _runes[member] = end > cap ? cap : end;
            member.Actor.Auras.Apply(Buff.WithDuration((_runes[member] - now).TotalSeconds), now);
        }
    }

    private void SameFight(SimulationContext ctx)
    {
        if (_fight == ctx) return;
        _fight = ctx;
        _runes.Clear();
        _runeScales.Clear();
    }

    public void ResetState()
    {
        _fight = null;
        _runes.Clear();
        _runeScales.Clear();
    }

    private bool _echoing;

    private bool Echoes(Ability? ability, HealingDone done) =>
        !_echoing && !done.IsPeriodic && !Vigour.GreaterHeal.FreeHealing
        && ability is GreaterHeal or CircleOfLight or RadiantBlast or AvatarOfLight or DawnbreakerOrb or RuneOfRenewal;

    public override void Connect()
    {
        Owner.Register(Buff);
        Owner.OnHealingDone += (done, ability, member, ctx) =>
        {
            if (!Echoes(ability, done) || !HasRune(member, ctx.CurrentTime)) return;
            double raw = done.Amount + done.Overheal;
            var source = ability!;
            ctx.Schedule(SimTime.Zero, c => Echo(c, member, raw, source), "Rune of Renewal: Echo");
        };
    }

    private void Echo(SimulationContext ctx, PartyMember member, double raw, Ability source)
    {
        double share = EchoShare * _runeScales.GetValueOrDefault(member, 1.0);
        foreach (var multiplier in PowerMultipliers) share *= multiplier(ctx);
        foreach (var multiplier in EchoMultipliers) share *= multiplier(source);
        double amount = raw * share;
        _echoing = true;
        try
        {
            ctx.ApplyHeal(Owner, this, member, amount, canCrit: false, 0.0, 1.0, 0.0, logId: EchoLogId);
        }
        finally
        {
            _echoing = false;
        }
        Vigour.GainRunes(EchoRunes(ctx, amount), ctx);
    }

    public const double EchoRuneIntellectCoefficient = 16;

    public double EchoRunes(SimulationContext ctx, double amount)
    {
        var now = ctx.CurrentTime;
        double stats = 1.0 + Owner.CritChance(now) + Owner.GetHaste(now) + Owner.Expertise(now) + Owner.SpiritPercent(now);
        return amount / (EchoRuneIntellectCoefficient * Owner.PrimaryAttribute(now) * stats);
    }

    private readonly Dictionary<PartyMember, double> _runeScales = new();

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        SameFight(ctx);
        bool grandDesign = GrandDesignNow(ctx);
        var members = CastMembers(ctx, Id);
        PayRunes(ctx, grandDesign);
        double power = Power(ctx, grandDesign);
        var now = ctx.CurrentTime;
        double scale = (Vigour.Auras.HasAura(RunicProliferation.Buff, now) ? RunicProliferation.RuneAbilityEnhancement : 1.0) * LastCastPower;
        foreach (var member in members)
        {
            double renewed = HasRune(member, now) ? RenewedHealMultiplier : 1.0;
            Heal(ctx, member, Constants.DirectHealIntCoefficient * power * renewed);
            _runes[member] = now + SimTime.FromSeconds(DurationSeconds);
            _runeScales[member] = scale;
            member.Actor.Auras.Apply(Buff, now);
        }
    }
}
