using FellowshipSim.Core.Customization.Legendaries;
using FellowshipSim.Core.Heroes.Ardeos.Abilities;
using FellowshipSim.Core.Heroes.Ardeos.Talents;

namespace FellowshipSim.Core.Heroes.Ardeos;

public sealed partial class Ardeos : Hero, ITargetEffects
{
    public const double CindersPerBurningEmber = 100.0;
    public const int MaxBurningEmbers = 4;

    public static readonly ResourceDef Cinders = new("Cinders", Max: HeroMaxResources, Initial: HeroResources);

    public static readonly TalentSlot[] TalentTree = TalentSlot.Tree(
        TalentSlot.InRow(1, 2,    SlowBurn.TalentId,           FrogSquad.TalentId,            GreatBallsOfFire.TalentId),
        TalentSlot.InRow(2, 1,    Backdraft.TalentId,          FlareUp.TalentId,              ApocalypticSurge.TalentId),
        TalentSlot.InRow(3, 2,    AgonizingBlaze.TalentId,     Firestarter.TalentId,          UndyingFlame.TalentId),
        TalentSlot.InRow(4, 1,    CascadingInferno.TalentId,   CrashAndBurn.TalentId,         CracklingInferno.TalentId),
        TalentSlot.InRow(5, 3,    RollingFlames.TalentId,      PyrophibianFrenzy.TalentId,    ReignOfFire.TalentId),
        TalentSlot.InRow(6, 1,    BurningInitiative.TalentId,  IntensifyingInferno.TalentId,  SpontaneousCombustion.TalentId));

    public override IReadOnlyList<TalentSlot> TalentTreeSlots => TalentTree;

    public override MainStat MainStat => HeroMainStat;

    public DotTracker Dots { get; private set; } = null!;

    public List<DamageOverTime> AllDots { get; } = new();

    private readonly List<Action<DamageOverTime>> _everyDot = new();

    public void ForEveryDot(Action<DamageOverTime> action)
    {
        _everyDot.Add(action);
        foreach (var dot in AllDots.ToList()) action(dot);
    }

    internal void AddDot(DamageOverTime dot)
    {
        AllDots.Add(dot);
        foreach (var action in _everyDot) action(dot);
    }

    public IEnumerable<AuraDef> TargetEffectAuras => AllDots.Select(d => d.Debuff);

    public TargetEffect? FindOn(EnemyTarget target, AuraName name, SimTime now, TargetEffectPick pick = TargetEffectPick.All)
    {
        var on = Dots.On(target);
        DotInstance? picked = null;
        var expiresAt = SimTime.Zero;
        var stacks = 0;
        for (var i = 0; i < on.Count; i++)
        {
            var dot = on[i];
            if (!dot.IsActive || dot.ExpiresAt <= now) continue;
            if (dot.Effect.AplName != name) continue;
            stacks += dot.Stacks;
            if (dot.ExpiresAt > expiresAt) expiresAt = dot.ExpiresAt;
            if (picked == null
                || (pick == TargetEffectPick.Oldest && dot.AppliedAt < picked.AppliedAt)
                || (pick == TargetEffectPick.Newest && dot.AppliedAt >= picked.AppliedAt)
                || (pick == TargetEffectPick.ExpiresFirst && dot.ExpiresAt < picked.ExpiresAt))
            {
                picked = dot;
            }
        }
        if (picked == null) return null;
        var effect = picked.Effect;
        var maxStacks = effect.Stacking == DotStacking.Concurrent ? int.MaxValue : effect.MaxStacks;
        return pick == TargetEffectPick.All
            ? new TargetEffect(expiresAt, stacks, maxStacks, SimTime.FromSeconds(effect.Duration))
            : new TargetEffect(picked.ExpiresAt, picked.Stacks, maxStacks, SimTime.FromSeconds(effect.Duration));
    }

    public int BurningEmbers => (int)Math.Floor(ResourceAmount(Cinders) / Tuned.CindersPerBurningEmber + Tolerance.CountRounding);

    public override void Initialize()
    {
        Dots = new DotTracker(this);
        AddResource(Cinders, Tuned.HeroMaxResources, Tuned.HeroResources);
        SpiritRefundResource = Cinders;
        ClassDamageTuning = Tuned.HeroBalancingDamageAura;
        Stats.BaseHealth = Tuned.HeroBaseHealth;
        Stats.StaminaToMaxHealth = Tuned.HeroStaminaToMaxHealthMultiplier;

        Abilities.Add(new FireBall(this));
        Abilities.Add(new FireFrogs(this));
        Abilities.Add(new EngulfingFlames(this));
        Abilities.Add(new SearingBlaze(this));
        Abilities.Add(new InfernalWave(this));
        Abilities.Add(new Detonate(this));
        Abilities.Add(new Wildfire(this));
        Abilities.Add(new Pyromania(this));
        Abilities.Add(new Apocalypse(this));
        Abilities.Add(new Incinerate(this));
    }

    public override void FinalizeBuild()
    {
        if (PassiveAuras.Contains(LegendaryStats.StrandOfEternity)) GetAbility<Detonate>()?.ModifyGlobalCooldownFromStrandOfEternity();
    }

    public void GainCinders(double amount, SimulationContext? ctx, EnemyTarget? from = null) => GainResource(Cinders, amount, ctx, from);

    public override void ResetForIteration()
    {
        ResetCombatState();
        Dots.Reset();
        foreach (var frogs in Abilities.OfType<FireFrogs>()) frogs.ResetState();
    }
}
