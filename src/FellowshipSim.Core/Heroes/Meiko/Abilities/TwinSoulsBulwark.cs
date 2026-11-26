namespace FellowshipSim.Core.Heroes.Meiko.Abilities;

/// <summary>
/// Ability 1082: "Split your soul into the Sibling of Wind and the Sibling of Earth for up to 20 seconds. You are in control
/// of the Sibling of Wind. SIBLING OF EARTH: While active, the Sibling of Earth forces all enemies within a 1000 radius to
/// attack it." 180 second cooldown.
/// In a sim the Sibling of Earth takes the enemies' hits on Meiko while it lives: each hit's raw amount ×
/// <see cref="Constants.IncomingDamageMultiplier"/> (IncomingDamageMultiplier MultiplyCompound of <c>GE_TauntTotem_Stats</c> on the
/// Sibling; combat logs: 0.300 of each hit's unmitigated amount on it in 7Zmfx9gq6HjvThzc fight 2) comes off its health, and Meiko takes none of it. It ends at <see cref="Constants.GMMCMeikoTauntTotemDurationC"/> s or at 0
/// health. A replay's hits are the log's, so there the Sibling takes nothing of Meiko's.
/// </summary>
public partial class TwinSoulsBulwark : MeikoAbility
{
    /// <summary>Effect 1491: Twin Souls: Bulwark on Meiko while the Sibling of Earth lives.</summary>
    public const int BuffEffectId = 1491;

    public static readonly AuraDef Buff = AuraDef.Effect(AbilityName, BuffEffectId, Constants.GMMCMeikoTauntTotemDurationC);

    // The Sibling of Earth's health left and its end, and the fight of the factor on Meiko's member.
    private double _siblingHealth;
    private SimTime _siblingEnd;
    private SimulationContext? _bound;

    /// <summary>The Sibling of Earth took a hit of the enemies', with the amount it took (Shattering Obelisk).</summary>
    public event Action<SimulationContext, double>? SiblingHit;

    /// <summary>The Sibling of Earth was destroyed at 0 health (Shattering Obelisk).</summary>
    public event Action<SimulationContext>? SiblingDestroyed;

    /// <summary>The Sibling of Earth's max health at the last cast.</summary>
    public double SiblingMaxHealth { get; private set; }

    /// <summary>The Sibling of Earth's health left.</summary>
    public double SiblingHealth => _siblingHealth;

    /// <summary>A multiplier on the Sibling of Earth's max health and duration (Shattering Obelisk).</summary>
    public double SiblingScale { get; set; } = 1.0;

    /// <summary>
    /// The Sibling of Earth's max health: Meiko's max health × (1 + <see cref="Constants.TotemHealthTotalSecondaryStatModifier"/>
    /// × (CritChance + Haste + Expertise + Spirit)), the attributes fractions with the crit base in (game data: the
    /// controller 1083's graph 172 to 1961, <c>GE_Shared_InstantMaxHealth_SetByCaller</c>, row
    /// <c>Meiko.TauntTotem.TotemHealthTotalSecondaryStatModifier</c> 2). Combat logs: 149,055 against Meiko's 45,307 in
    /// 7Zmfx9gq6HjvThzc fight 2.
    /// </summary>
    public double SiblingHealthFor(double maxHealth, SimTime now) => maxHealth
        * (1.0 + Constants.TotemHealthTotalSecondaryStatModifier * (Owner.CritChance(now) + Owner.GetHaste(now) + Owner.Expertise(now) + Owner.SpiritPercent(now)));

    public TwinSoulsBulwark(Meiko owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        SetCooldown(AbilityCooldown);
        // Combat logs (7Zmfx9gq6HjvThzc fight 2 @ 14.326): Spirit Palm follows 0.57s after the cast.
        IgnoresGcd = true;
        owner.OnIncomingHit += TakeHit;
        // The Sibling ends with its aura: destroyed (TakeHit removes it) or at its duration.
        owner.Auras.OnRemoved += (aura, time) =>
        {
            if (aura.Def.LogId != Buff.LogId || Owner.FollowsLog || _bound is not { } ctx) return;
            double left = _siblingHealth;
            _siblingHealth = 0;
            SiblingEnded?.Invoke(ctx, time, left);
        };
    }

    /// <summary>
    /// The Sibling of Earth ended in a sim, destroyed or at its duration, at the time given, with the health it had left: 0
    /// when destroyed (Earthen Skin, Shattering Obelisk).
    /// </summary>
    public event Action<SimulationContext, SimTime, double>? SiblingEnded;

    /// <summary>True while the Sibling of Earth lives in a sim.</summary>
    public bool SiblingActive(SimTime now) => _siblingHealth > 0 && now < _siblingEnd;

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        TriggerCooldown(ctx);
        double seconds = Constants.GMMCMeikoTauntTotemDurationC * SiblingScale;
        Owner.Auras.Apply(SiblingScale == 1.0 ? Buff : Buff with { Duration = SimTime.FromSeconds(seconds) }, ctx.CurrentTime);
        if (Owner.FollowsLog) return;
        if (!ReferenceEquals(_bound, ctx))
        {
            _bound = ctx;
            ctx.HeroMember.IncomingDamageFactors += (_, _) => _tookHit ? 0.0 : 1.0;
        }
        SiblingMaxHealth = SiblingHealthFor(ctx.HeroMember.Health.Max, ctx.CurrentTime) * SiblingScale;
        _siblingHealth = SiblingMaxHealth;
        _siblingEnd = ctx.CurrentTime + SimTime.FromSeconds(seconds);
    }

    // True while the hit being dealt is the Sibling's: Meiko's factor is 0 for it, the breaking hit too.
    private bool _tookHit;

    // The hit's raw amount times the Sibling's multipliers comes off its health; Meiko's factor is 0 for the hit.
    private void TakeHit(IncomingHit hit, SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        _tookHit = false;
        if (!ReferenceEquals(ctx, _bound) || !SiblingActive(now)) return;
        _tookHit = true;
        double taken = Math.Min(_siblingHealth, hit.Amount * Constants.IncomingDamageMultiplier);
        _siblingHealth -= taken;
        SiblingHit?.Invoke(ctx, taken);
        if (_siblingHealth > 0) return;
        Owner.Auras.Remove(Buff, now);
        SiblingDestroyed?.Invoke(ctx);
    }

    /// <summary>A new fight starts with no Sibling.</summary>
    public void Reset()
    {
        _siblingHealth = 0;
        _siblingEnd = SimTime.Zero;
        _tookHit = false;
    }
}
