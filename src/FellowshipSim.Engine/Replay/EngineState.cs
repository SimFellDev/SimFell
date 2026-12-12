namespace FellowshipSim.Engine.Replay;

public sealed record EngineState(double Time, EngineHero Hero, EngineTarget? Target, EngineHit? Hit, EngineCast? Cast)
{
    public static EngineState Capture(SimulationContext ctx, EnemyTarget? target, in HitRequest? hit = null, double? releasedAt = null,
        double? landedAt = null, Ability? cast = null, string? refusal = null)
    {
        var now = ctx.CurrentTime;
        var hero = ctx.Player;
        var heroState = new EngineHero(
            hero.PrimaryAttribute(now),
            hero.CritChance(now),
            hero.CritChanceAgainst(target, now),
            hero.CritMultiplier(now),
            hero.GetHaste(now),
            hero.Expertise(now),
            hero.SpiritPercent(now),
            hero.DamageScale(now),
            hero.ResourceDefs.Select(r => new EngineResource(r.Name, hero.Resources.Get(r).Current, hero.Resources.Get(r).Max)).ToArray(),
            hero.GlobalCooldownEndTime.TotalSeconds,
            hero.CurrentCast?.Ability.Name,
            hero.CurrentChannel?.Ability.Name,
            Auras(hero.Auras, now),
            ctx.ActiveEnemies.Count);

        var targetState = target == null ? null : new EngineTarget(
            target.Id, target.InstanceId, target.Name, target.HealthFraction, Auras(target.Auras, now),
            target.Auras.Fold(StatType.IncomingDamageMultiplier, 1.0, now));

        EngineHit? hitState = null;
        if (hit is { } logged)
        {
            var pending = ctx.CurrentHit is { } current && current.AbilityId == logged.AbilityId && current.Target == logged.Target ? current : null;
            hitState = new EngineHit(
                logged.AbilityName, logged.AbilityId, logged.BaseDamage,
                pending?.Ability != null ? pending.DamageMultiplier : null,
                pending?.Ability is { } ability ? hero.AbilityDamageMultiplier(ability, now) : null,
                hero.DamageMultiplierAgainst(logged.Target, now),
                logged.CritChance, pending?.CastCritChance, pending?.ExtraCritChance, logged.CritMultiplier, logged.TickFraction, pending?.Snapshot,
                releasedAt ?? logged.Time.TotalSeconds, landedAt);
        }

        EngineCast? castState = null;
        if (cast != null)
        {
            var cooldown = hero.FindCooldown(cast);
            var charges = cooldown?.ChargesAt(now) ?? cast.MaxCharges;
            castState = new EngineCast(
                cast.Name,
                cast.GetAdjustedCastTime(now).TotalSeconds,
                cast.GlobalCooldownSeconds ?? hero.GlobalCooldownSeconds,
                cast.GlobalCooldownScalesWithHaste ?? hero.GlobalCooldownScalesWithHaste,
                cooldown == null || charges > 0 ? 0.0 : Math.Max(0.0, (cooldown.NextChargeAt - now).TotalSeconds),
                charges,
                hero.CooldownRate(cast, now),
                refusal);
        }

        return new EngineState(now.TotalSeconds, heroState, targetState, hitState, castState);
    }

    private static EngineAura[] Auras(AuraContainer auras, SimTime now) =>
        auras.Active(now).Select(a => new EngineAura(a.Name, a.LogId, a.Stacks,
            a.ExpiresAt == SimTime.Infinite ? null : (a.ExpiresAt - now).TotalSeconds, a.Modifiers)).ToArray();
}

public sealed record EngineHero(
    double PrimaryAttribute,
    double CritChance,
    double CritChanceAgainstTarget,
    double CritMultiplier,
    double Haste,
    double Expertise,
    double Spirit,
    double DamageScale,
    IReadOnlyList<EngineResource> Resources,
    double GlobalCooldownEnd,
    string? CurrentCast,
    string? CurrentChannel,
    IReadOnlyList<EngineAura> Auras,
    int ActiveEnemies);

public sealed record EngineResource(string Name, double Current, double Max);

public sealed record EngineAura(string Name, int LogId, int Stacks, double? SecondsLeft, IReadOnlyList<StatModifier> Modifiers)
{
    public IEnumerable<string> ModifierTexts =>
        Modifiers.Select(m => $"{Name} x{Stacks}: {m.Type} {m.Op} {m.Value.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture)}");
}

public sealed record EngineTarget(int Id, int InstanceId, string Name, double HealthFraction, IReadOnlyList<EngineAura> Auras,
    double IncomingDamageMultiplier);

public sealed record EngineHit(
    string AbilityName,
    int AbilityId,
    double BaseDamage,
    double? HitDamageMultiplier,
    double? AbilityDamageMultiplier,
    double TargetDamageMultiplier,
    double CritChance,
    double? CastCritChance,
    double? ExtraCritChance,
    double CritMultiplier,
    double TickFraction,
    bool? Snapshot,
    double ReleaseTime,
    double? LandingTime);

public sealed record EngineCast(
    string Ability,
    double CastTime,
    double GlobalCooldown,
    bool GlobalCooldownScalesWithHaste,
    double CooldownLeft,
    int Charges,
    double CooldownRate,
    string? Refusal);
