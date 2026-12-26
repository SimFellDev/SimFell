using FellowshipSim.Core.Heroes.Elarion.Abilities;
using FellowshipSim.Core.Heroes.Elarion.Talents;

namespace FellowshipSim.Core.Heroes.Elarion;

public sealed partial class Elarion : Hero
{
    public const double FocusPerSecond = 5.0;

    public const double FocusTickSeconds = 0.1;

    public static readonly ResourceDef Focus = new("Focus", Max: HeroMaxResources, Initial: HeroResources);

    public const double SpiritPointsPerRefund = 1.0;

    public const int RefundMarkStacks = 5;
    public const int RefundNearbyMarkStacks = 2;
    public const int RefundNearbyEnemies = 2;

    public static readonly ProcKey RefundMarkTargetProcKey = ProcKey.Of("lunarlight_mark_refund_target");

    public static readonly TalentSlot[] TalentTree = TalentSlot.Tree(
        TalentSlot.InRow(1, 2,    FocusedExpanse.TalentId,     PiercingSeekers.TalentId,      ResurgentWinds.TalentId),
        TalentSlot.InRow(2, 1,    DeadlyFocus.TalentId,        Fusillade.TalentId,            SkywardMunitions.TalentId),
        TalentSlot.InRow(3, 2,    RepeatingStars.TalentId,     LunarFury.TalentId,            LethalShots.TalentId),
        TalentSlot.InRow(4, 1,    RisingMoon.TalentId,         LunarlightAffinity.TalentId,   StrikersAim.TalentId),
        TalentSlot.InRow(5, 3,    FerventSupremacy.TalentId,   ImpendingHeartseeker.TalentId, FinalCrescendo.TalentId),
        TalentSlot.InRow(6, 1,    LastLights.TalentId,         SwiftReload.TalentId,          SkylitGrace.TalentId));

    public override IReadOnlyList<TalentSlot> TalentTreeSlots => TalentTree;

    public override MainStat MainStat => HeroMainStat;

    public List<Func<SimTime, double>> FocusCostMultipliers { get; } = new();

    public LunarlightSalvo Salvo { get; private set; } = null!;

    public override void Initialize()
    {
        AddResource(Focus, Tuned.HeroMaxResources, Tuned.HeroResources);
        SpiritRefundResource = Focus;
        ClassDamageTuning = Tuned.HeroBalancingDamageAura;
        Stats.BaseHealth = Tuned.HeroBaseHealth;
        Stats.StaminaToMaxHealth = Tuned.HeroStaminaToMaxHealthMultiplier;
        SpiritPointsPerSpiritRefund = Tuned.SpiritPointsPerRefund;

        Salvo = new LunarlightSalvo(this);
        Register(LunarlightMark.Debuff);

        Abilities.Add(new Shoot(this));
        Abilities.Add(new FocusedShot(this));
        Abilities.Add(new CelestialShot(this));
        Abilities.Add(new Multishot(this));
        Abilities.Add(new HighwindArrow(this));
        Abilities.Add(new HeartseekerBarrage(this));
        Abilities.Add(new StarfallVolley(this));
        Abilities.Add(new LunarlightMark(this));
        Abilities.Add(new SkystridersGrace(this));
        Abilities.Add(new SkystridersSupremacy(this));
        Abilities.Add(new EventHorizon(this));

        OnSpiritRefund += (_, _, ctx) => MarkOnRefund(ctx);
        Auras.OnGained += (_, _, now) => RegenerateFocus(now);
        Auras.OnRemoved += (_, now) => RegenerateFocus(now);
    }

    private void MarkOnRefund(SimulationContext ctx)
    {
        var target = CurrentTarget is { IsSleeping: false } current ? current : ctx.ActiveEnemies.FirstOrDefault();
        if (target == null) return;
        LunarlightMark.Mark(ctx, target, Tuned.RefundMarkStacks);
        var chosen = 0;
        foreach (var enemy in ctx.ActiveEnemiesExcept(target))
        {
            if (chosen == Tuned.RefundNearbyEnemies) break;
            if (!ctx.Outcomes.RollProc(RefundMarkTargetProcKey, 1.0, ctx, enemy)) continue;
            LunarlightMark.Mark(ctx, enemy, Tuned.RefundNearbyMarkStacks);
            chosen++;
        }
    }

    private SimTime _focusRegeneratedAt;
    private double _focusRate;

    public double FocusRate(SimTime now) => Tuned.FocusPerSecond * (1.0 + GetHaste(now));

    public void RegenerateFocus(SimTime now)
    {
        if (now <= _focusRegeneratedAt)
        {
            if (now == _focusRegeneratedAt) _focusRate = FocusRate(now);
            return;
        }
        var seconds = (now - _focusRegeneratedAt).TotalSeconds;
        _focusRegeneratedAt = now;
        var state = Resources.Get(Focus);
        state.Current = Math.Min(state.Max, state.Current + _focusRate * seconds);
        _focusRate = FocusRate(now);
    }

    public double FocusAt(SimTime now)
    {
        RegenerateFocus(now);
        return ResourceAmount(Focus);
    }

    public double FocusCostMultiplier(SimTime now)
    {
        var multiplier = 1.0;
        foreach (var costMultiplier in FocusCostMultipliers) multiplier *= costMultiplier(now);
        return multiplier;
    }

    public void SpendFocus(double amount, SimulationContext ctx)
    {
        RegenerateFocus(ctx.CurrentTime);
        SpendResource(Focus, amount, ctx);
    }

    public void GainFocus(double amount, SimulationContext ctx, EnemyTarget? from = null)
    {
        RegenerateFocus(ctx.CurrentTime);
        GainResource(Focus, amount, ctx, from);
    }

    protected override void OnFightBegins(SimulationContext ctx)
    {
        _focusRegeneratedAt = ctx.CurrentTime;
        _focusRate = FocusRate(ctx.CurrentTime);
        void Tick(SimulationContext tickContext)
        {
            RegenerateFocus(tickContext.CurrentTime);
            tickContext.Schedule(SimTime.FromSeconds(Tuned.FocusTickSeconds), Tick, "Focus regeneration");
        }
        ctx.Schedule(SimTime.FromSeconds(Tuned.FocusTickSeconds), Tick, "Focus regeneration");
    }

    public override void ResetForIteration()
    {
        ResetCombatState();
        _focusRegeneratedAt = SimTime.Zero;
        _focusRate = 0;
        foreach (var ability in Abilities.OfType<ElarionAbility>()) ability.ResetState();
    }
}
