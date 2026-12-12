namespace FellowshipSim.Core.APL.Expressions;

public partial class PropertyExpression
{
    private static readonly string[] PickedProperties = [RemainsProperty, "refreshable"];

    private static IReadOnlyCollection<string> DebuffProperties =>
        [.. AuraProperties.Keys, .. new[] { OldestPick, NewestPick }.SelectMany(pick => PickedProperties.Select(p => $"{pick}.{p}"))];

    public static IReadOnlyDictionary<string, Func<SimulationContext, SimTime>> Countdowns { get; } =
        new Dictionary<string, Func<SimulationContext, SimTime>>
        {
            [TargetTimeToDieValue] = TargetDiesAt,
            [FightRemainsValue] = ctx => ctx.FightEnd,
            [AddsInValue] = ctx => ctx.NextTrashAt,
            [BossInValue] = ctx => ctx.NextBossAt,
        };

    public static IReadOnlyDictionary<string, AplDescribed<Func<Hero, SimulationContext, double>>> Named { get; } =
        new Dictionary<string, AplDescribed<Func<Hero, SimulationContext, double>>>
        {
            ["active_enemies"] = new(new("Enemies in combat", "The number of enemies in combat. The minimum is 1."),
                (_, ctx) => Math.Max(1, ctx.ActiveEnemies.Count)),
            ["target.health.pct"] = new(new("Target health %", "The health of the target, in percent. 100 if there is no target."),
                (_, ctx) => ctx.Player.CurrentTarget?.HealthPercent ?? FullHealthPercent),
            ["target.health"] = new(new("Target health", "The current health of the target. 0 if there is no target."),
                (_, ctx) => ctx.Player.CurrentTarget?.CurrentHealth ?? 0.0),
            [TargetTimeToDieValue] = new(new("Target time to die", "Seconds until the target dies: from its health loss per second since it arrived, its group's dies or the end of its pull duration, or the end of a training dummy fight. The end of the fight before a dungeon enemy with hit points takes damage. 0 if there is no target."),
                (_, ctx) => SecondsUntil(ctx, TargetDiesAt(ctx))),
            ["target.is_boss"] = new(new("Target is a boss", "1 if the target is a boss. Otherwise 0."),
                (_, ctx) => ctx.Player.CurrentTarget is { IsBoss: true } ? 1.0 : 0.0),
            ["target.is_priority"] = new(new("Target is a priority target", "1 if the target is a priority target of a trash pull. Otherwise 0."),
                (_, ctx) => ctx.Player.CurrentTarget is { IsPriority: true } ? 1.0 : 0.0),
            ["target.casting"] = new(new("Target is casting", "1 if the target is casting an interruptible ability. Otherwise 0."),
                (_, ctx) => ctx.Player.CurrentTarget is { IsCasting: true } ? 1.0 : 0.0),
            ["target.targets_hero"] = new(new("Target attacks the hero", "1 in the sim of a tank hero with incoming damage, whose damage pattern hits the hero. Otherwise 0."),
                (_, ctx) => ctx.Player.CurrentTarget != null && ctx.ExternalHealing != null ? 1.0 : 0.0),
            [TargetCastRemainsValue] = new(new("Target cast time remaining", "Seconds until the cast of the target ends. 0 if the target is not casting."),
                (_, ctx) => CastRemains(ctx, ctx.CurrentTime)),
            [TimeValue] = new(new("Fight time", "Seconds since the fight started."),
                (_, ctx) => ctx.CurrentTime.TotalSeconds),
            ["gcd"] = new(new("Global cooldown", "The length of the global cooldown, in seconds. The value is the base global cooldown of the hero divided by (1 + haste). Example: a base of 1.5 at 25% haste gives 1.2. The value is the full length. It is not the time that remains on the current global cooldown."),
                (hero, ctx) => Gcd(hero, ctx.CurrentTime)),
            ["gcd.max"] = new(new("Global cooldown (max)", "The same value as gcd: the length of the global cooldown, in seconds."),
                (hero, ctx) => Gcd(hero, ctx.CurrentTime)),
            ["dungeon_event.adds.exists"] = new(new("Trash pull", "1 while a dungeon enemy that is not a boss is in combat. Otherwise 0."),
                (_, ctx) => ctx.Trash ? 1.0 : 0.0),
            ["dungeon_event.adds.count"] = new(new("Trash enemies", "The number of dungeon enemies in combat that are not bosses. 0 if there are none."),
                (_, ctx) => ctx.Trash ? CountActive(ctx, boss: false) : 0.0),
            [AddsInValue] = new(new("Next trash pull in", $"Seconds until the next pull of a dungeon with enemies that are not bosses starts, an estimate from the pulls so far. {NeverIn} if no such pull follows, or before damage gives an estimate."),
                (_, ctx) => SecondsUntil(ctx, ctx.NextTrashAt)),
            ["dungeon_event.boss.exists"] = new(new("Boss fight", "1 while a dungeon boss is in combat, or in a training dummy fight against a boss. Otherwise 0. A boss that is not the final boss is dungeon_event.boss.exists & !dungeon_event.boss.final."),
                (_, ctx) => ctx.Boss ? 1.0 : 0.0),
            ["dungeon_event.boss.count"] = new(new("Bosses", "The number of bosses in combat. A council of three bosses gives 3."),
                (_, ctx) => CountActive(ctx, boss: true)),
            ["dungeon_event.boss.final"] = new(new("Final boss", "1 while the final boss of a dungeon is in combat. Otherwise 0."),
                (_, ctx) => ctx.FinalBoss ? 1.0 : 0.0),
            [BossInValue] = new(new("Next boss in", $"Seconds until the next pull of a dungeon with a boss starts, an estimate from the pulls so far. {NeverIn} if no boss follows, or before damage gives an estimate."),
                (_, ctx) => SecondsUntil(ctx, ctx.NextBossAt)),
            [FightRemainsValue] = new(new("Fight time remaining", "Seconds until the fight ends. In a dungeon, an estimate from the pulls so far, at most the time to the time limit."),
                (_, ctx) => SecondsUntil(ctx, ctx.FightEnd)),
            ["health"] = new(new("Health", "The current health of the hero."),
                (_, ctx) => ctx.HeroMember.Health.Current),
            ["health.max"] = new(new("Max health", "The maximum health of the hero."),
                (_, ctx) => ctx.HeroMember.Health.Max),
            ["health.pct"] = new(new("Health %", "The health of the hero, in percent of its maximum health."),
                (_, ctx) => HealthPercent(ctx.HeroMember)),
            ["health.deficit"] = new(new("Missing health", "The maximum health of the hero minus its current health."),
                (_, ctx) => Deficit(ctx.HeroMember)),
            [AbsorbValue] = new(new("Absorb", "The sum of the amounts left on the absorbs of the hero."),
                (_, ctx) => ctx.HeroMember.AbsorbAmount(ctx.CurrentTime)),
            ["party.size"] = new(new("Party members", "The number of members of the party, the hero included."),
                (_, ctx) => ctx.Party.Count),
            ["party.alive"] = new(new("Living party members", "The number of living members of the party, the hero included."),
                (_, ctx) => CountMembers(ctx, dead: false)),
            ["party.dead"] = new(new("Dead party members", "The number of dead members of the party."),
                (_, ctx) => CountMembers(ctx, dead: true)),
            ["party.health.pct.min"] = new(new("Lowest party health %", "The lowest health of a living party member, in percent of its maximum health. 0 if no member is alive."),
                (_, ctx) => LowestHealthPercent(ctx)),
            ["party.health.pct.avg"] = new(new("Mean party health %", "The mean health of the living party members, each in percent of its maximum health. 0 if no member is alive."),
                (_, ctx) => MeanHealthPercent(ctx)),
            ["party.deficit"] = new(new("Party missing health", "The sum of the missing health of the living party members: each maximum health minus current health."),
                (_, ctx) => PartyDeficit(ctx)),
            ["tank.health.pct"] = new(new("Tank health %", "The health of the first living party member with the tank role, in percent of its maximum health. 100 if no tank is alive."),
                (_, ctx) => RoleHealthPercent(ctx, Role.Tank)),
            ["healer.health.pct"] = new(new("Healer health %", "The health of the first living party member with the healer role, in percent of its maximum health. 100 if no healer is alive."),
                (_, ctx) => RoleHealthPercent(ctx, Role.Healer)),
        };

    public static IReadOnlyDictionary<string, AplDescribed<Func<PartyMember, SimulationContext, double>>> MemberValues { get; } =
        new Dictionary<string, AplDescribed<Func<PartyMember, SimulationContext, double>>>
        {
            ["health.pct"] = new(new("Member health %", "The health of the party member, in percent of its maximum health."),
                (member, _) => HealthPercent(member)),
            ["health.deficit"] = new(new("Member missing health", "The maximum health of the party member minus its current health."),
                (member, _) => Deficit(member)),
            [AbsorbValue] = new(new("Member absorb", "The sum of the amounts left on the absorbs of the party member."),
                (member, ctx) => member.AbsorbAmount(ctx.CurrentTime)),
            ["role.tank"] = new(new("Member is a tank", "1 if the party member has the tank role. Otherwise 0."),
                (member, _) => member.Spec.Role == Role.Tank ? 1.0 : 0.0),
            ["role.healer"] = new(new("Member is a healer", "1 if the party member has the healer role. Otherwise 0."),
                (member, _) => member.Spec.Role == Role.Healer ? 1.0 : 0.0),
            ["role.dps"] = new(new("Member is a DPS hero", "1 if the party member has the DPS role. Otherwise 0."),
                (member, _) => member.Spec.Role == Role.Dps ? 1.0 : 0.0),
            ["is_hero"] = new(new("Member is the hero", "1 if the party member is the hero. Otherwise 0."),
                (member, _) => member.IsHero ? 1.0 : 0.0),
        };

    public static IReadOnlyList<string> MemberAuraProperties { get; } = ["up", RemainsProperty];

    private static readonly Dictionary<string, AplDescribed<BoundAura.AuraProperty>> AuraProperties = new()
    {
        ["up"] = new(new("Up", "1 if the aura is up. Otherwise 0."), BoundAura.AuraProperty.Up),
        ["ticking"] = new(new("Ticking", "The same value as up: 1 if the aura is up. Otherwise 0."), BoundAura.AuraProperty.Up),
        ["down"] = new(new("Down", "1 if the aura is down. Otherwise 0."), BoundAura.AuraProperty.Down),
        ["stack"] = new(new("Stacks", "The number of stacks of the aura. 0 if the aura is down."), BoundAura.AuraProperty.Stack),
        ["react"] = new(new("Stacks (react)", "The same value as stack: the number of stacks of the aura. 0 if the aura is down."), BoundAura.AuraProperty.Stack),
        ["at_max_stacks"] = new(new("At max stacks", "1 if the aura has its maximum number of stacks. Otherwise 0."), BoundAura.AuraProperty.AtMaxStacks),
        [RemainsProperty] = new(new("Time remaining", "Seconds until the aura expires. 0 if the aura is down. For an aura that does not expire, the value is a very large number."),
            BoundAura.AuraProperty.Remains),
        ["refreshable"] = new(new("Refreshable", $"1 if the aura is down or in the last {RefreshableFraction * 100}% of its duration. Otherwise 0."),
            BoundAura.AuraProperty.Refreshable),
    };

    private static readonly Dictionary<string, AplDescribed<BoundCooldown.CooldownProperty>> CooldownProperties = new()
    {
        ["ready"] = new(new("Ready", "1 if the ability has a charge ready. Otherwise 0."), BoundCooldown.CooldownProperty.Ready),
        ["up"] = new(new("Ready (up)", "The same value as ready: 1 if the ability has a charge ready. Otherwise 0."), BoundCooldown.CooldownProperty.Ready),
        [RemainsProperty] = new(new("Time until ready", "Seconds until the ability has a charge ready. 0 if a charge is ready now."), BoundCooldown.CooldownProperty.Remains),
        ["charges"] = new(new("Charges", "The number of charges that are ready now."), BoundCooldown.CooldownProperty.Charges),
        ["duration"] = new(new("Cooldown", "The base cooldown of the ability, in seconds."), BoundCooldown.CooldownProperty.Duration),
        ["full_recharge_time"] = new(new("Time to full charges",
                "Seconds until all charges of the ability are ready. The value is the time that remains on the charge that recharges now, plus a full cooldown for each other missing charge. 0 if all charges are ready."),
            BoundCooldown.CooldownProperty.FullRechargeTime),
        ["charges_fractional"] = new(new("Charges (fractional)",
                "The number of charges that are ready, plus the recharged part of the next charge. Example: 1.25 is a ready charge and a quarter of the next charge. If all charges are ready, the value is equal to charges."),
            BoundCooldown.CooldownProperty.ChargesFractional),
    };

    private static readonly Dictionary<string, AplDescribed<Func<Ability?, SimTime, double>>> ActionProperties = new()
    {
        ["execute_time"] = new(new("Cast time", "The hasted cast time, in seconds. For an instant ability, the value is the hasted global cooldown."),
            (ability, now) => ability == null ? 0.0 : ability.IsInstant ? Gcd(ability.Owner, now) : ability.GetAdjustedCastTime(now).TotalSeconds),
    };

    private static readonly Dictionary<string, AplDoc> ChannelProperties = new()
    {
        [ChannelTicksProperty] = new("Channel ticks", "The number of ticks of the channel so far. 0 if the channel of the ability does not run."),
        [ChannelSecondsProperty] = new("Channel time", "Seconds since the channel started, after the cast time of the ability. 0 if the channel of the ability does not run."),
        [ChannelPercentProperty] = new("Channel time %", "The part of the channel duration that has gone, in percent. 0 if the channel of the ability does not run."),
    };

    public static IReadOnlyDictionary<string, IReadOnlyCollection<string>> Scopes { get; } =
        new Dictionary<string, IReadOnlyCollection<string>>
        {
            [BuffScope] = AuraProperties.Keys,
            [DebuffScope] = DebuffProperties,
            [DotScope] = DebuffProperties,
            [CooldownScope] = CooldownProperties.Keys,
            [ActionScope] = ActionProperties.Keys,
            [ChannelScope] = ChannelProperties.Keys,
        };

    public static IReadOnlyDictionary<string, AplDescribed<Func<Hero, string, bool>>> BuildScopes { get; } =
        new Dictionary<string, AplDescribed<Func<Hero, string, bool>>>
        {
            [TalentScope] = new(new("Talent", "1 if the build has the talent. Otherwise 0."),
                (hero, name) => hero.Talents.Any(t => AplNames.Slug(t.Name) == name)),
            [BlessingScope] = new(new("Blessing", "1 if the build has the blessing. Otherwise 0."),
                (hero, name) => hero.Glyphs.Any(b => AplNames.Slug(b.Name) == name)),
            [LegendaryScope] = new(new("Legendary", "1 if the build has the legendary. Otherwise 0."),
                (hero, name) => hero.Legendaries.Any(l => AplNames.Slug(l.Name) == name)),
            [WeaponTraitScope] = new(new("Weapon trait", "1 if the build has the weapon trait. Otherwise 0."),
                (hero, name) => hero.Augmentations.Any(t => AplNames.Slug(t.Name) == name)),
            [WeaponScope] = new(new("Weapon", "1 if the name of the equipped weapon, or of its weapon ability, starts with this name. Otherwise 0."),
                (hero, name) =>
                    (hero.EquippedWeapon != null && AplNames.Slug(hero.EquippedWeapon.Name).StartsWith(name, StringComparison.Ordinal))
                    || (hero.WeaponAbility != null && AplNames.Slug(hero.WeaponAbility.Name).StartsWith(name, StringComparison.Ordinal))),
        };

    public static IReadOnlyDictionary<string, AplDoc> ScopeDocs { get; } = new Dictionary<string, AplDoc>
    {
        [BuffScope] = new("Buff", "An aura on the hero."),
        [DebuffScope] = new("Debuff on target", "An aura or effect from the hero on the current target."),
        [DotScope] = new("Dot on target", "The same as debuff: an aura or effect from the hero on the current target."),
        [CooldownScope] = new("Cooldown", "The cooldown and charges of an ability."),
        [ActionScope] = new("Action", "The cast of an ability."),
        [ChannelScope] = new("Channel", "The channel of an ability while it runs."),
        [ActiveDotScope] = new("Enemies with debuff", "The number of enemies in combat that have the debuff."),
        [VariableScope] = new("Variable", "The value that a variable action set in this fight. Before a variable action sets it, the value is the default of the variable."),
        [PrevScope] = new("Previous action", "1 if the last ability the hero started to cast is this ability. Otherwise 0. 0 before the first cast of the fight."),
        [PrevGcdScope] = new("Previous GCD action", "1 if the last ability the hero started to cast on the global cooldown is this ability. Otherwise 0. A cast off the global cooldown leaves it as it is. 0 before the first cast on the global cooldown."),
        [MemberScope] = new("Party member", "A value of a party member. In the target_if of an ability that targets a party member, each member in turn; in the if of that action, the member it picked. Anywhere else, the hero."),
        [MemberBuffScope] = new("Buff on party member", "An aura on a party member: the member that member.* reads."),
    };

    public static IReadOnlyDictionary<string, Func<string, string>> ActionValues { get; } = new Dictionary<string, Func<string, string>>
    {
        ["refreshable"] = ability => $"{DebuffScope}.{ability}.refreshable",
        ["ticking"] = ability => $"{DebuffScope}.{ability}.ticking",
        ["full_recharge_time"] = ability => $"{CooldownScope}.{ability}.full_recharge_time",
        ["charges"] = ability => $"{CooldownScope}.{ability}.charges",
        ["charges_fractional"] = ability => $"{CooldownScope}.{ability}.charges_fractional",
        ["execute_time"] = ability => $"{ActionScope}.{ability}.execute_time",
        ["cast_time"] = ability => $"{ActionScope}.{ability}.execute_time",
        [ChannelTicksProperty] = ability => $"{ChannelScope}.{ability}.{ChannelTicksProperty}",
        [ChannelSecondsProperty] = ability => $"{ChannelScope}.{ability}.{ChannelSecondsProperty}",
        [ChannelPercentProperty] = ability => $"{ChannelScope}.{ability}.{ChannelPercentProperty}",
    };
}
