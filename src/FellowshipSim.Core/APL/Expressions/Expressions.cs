using FellowshipSim.Core.Heroes.Rime;

namespace FellowshipSim.Core.APL.Expressions;

public class ConstantExpression : IAplExpression
{
    public double Value { get; }

    public ConstantExpression(double value) => Value = value;

    public bool Evaluate(Hero hero, SimulationContext ctx) => Math.Abs(Value) > Tolerance.AplTruth;

    public double EvaluateNumeric(Hero hero, SimulationContext ctx) => Value;

    public override string ToString() => Value.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

public partial class PropertyExpression : IAplExpression
{
    public const string ResourcePrefix = "resource.";
    public const string DeficitSuffix = ".deficit";
    public const string BuffScope = "buff";
    public const string DebuffScope = "debuff";
    public const string DotScope = "dot";
    public const string ActiveDotScope = "active_dot";
    public const string CooldownScope = "cooldown";
    public const string ActionScope = "action";
    public const string ChannelScope = "channel";
    public const string TalentScope = "talent";
    public const string BlessingScope = "blessing";
    public const string LegendaryScope = "legendary";
    public const string WeaponScope = "weapon";
    public const string WeaponTraitScope = "weapon_trait";
    public const string VariableScope = "variable";
    public const string PrevScope = "prev";
    public const string PrevGcdScope = "prev_gcd";
    public const string MemberScope = "member";
    public const string MemberBuffScope = MemberScope + "." + BuffScope;

    public const string OldestPick = "oldest";
    public const string NewestPick = "newest";

    public const string RemainsProperty = "remains";

    public const string TimeValue = "time";
    public const string TargetCastRemainsValue = "target.cast.remains";
    public const string TargetTimeToDieValue = "target.time_to_die";
    public const string FightRemainsValue = "dungeon_event.fight.remains";
    public const string AddsInValue = "dungeon_event.adds.in";
    public const string BossInValue = "dungeon_event.boss.in";

    private const string TankPrefix = "tank.";
    private const string IncomingDamagePrefix = "incoming_damage_";
    private const string IncomingHitsPrefix = "incoming_hits_";
    private const string SecondsSuffix = "s";
    private const string SecondsPercentSuffix = "s.pct";

    public const double FullHealthPercent = 100.0;

    public const int IncomingDamageExampleSeconds = 5;

    private const int NamedPathParts = 2;
    private const int PropertyPathParts = 3;
    private const int PickedPathParts = 4;
    private const int MemberBuffPathParts = 4;
    private const int PropertyPart = 2;
    private const int PickPart = 2;
    private const int PickedPropertyPart = 3;
    private const int MemberBuffNamePart = 2;
    private const int MemberBuffPropertyPart = 3;
    private const int PickPropertyParts = 2;

    private readonly record struct IncomingDamageMember(string Prefix, string Label, string Whose, Func<SimulationContext, PartyMember?> Member);

    public const double RefreshableFraction = 0.3;

    public const double NeverIn = 10_000.0;

    public static SimTime TargetDiesAt(SimulationContext ctx) => ctx.Player.CurrentTarget is not { } target ? SimTime.Zero
        : target.DiesAt != SimTime.Infinite ? target.DiesAt : ctx.FightEnd;

    public static double SecondsUntil(SimulationContext ctx, SimTime end) =>
        end == SimTime.Infinite ? NeverIn : (end - ctx.CurrentTime).TotalSeconds;

    public static double CastRemains(SimulationContext ctx, SimTime time) =>
        ctx.Player.CurrentTarget is { IsCasting: true } target ? Math.Max(0.0, (target.CastEnd - time).TotalSeconds) : 0.0;

    private static int CountActive(SimulationContext ctx, bool boss)
    {
        var count = 0;
        foreach (var enemy in ctx.ActiveEnemies)
        {
            if (enemy.IsBoss == boss) count++;
        }
        return count;
    }

    public const string AbsorbValue = "absorb";

    public static double HealthPercent(PartyMember member) => member.Health.Share * Percentage.PerFraction;

    public static double Deficit(PartyMember member) => member.Health.Max - member.Health.Current;

    private static int CountMembers(SimulationContext ctx, bool dead)
    {
        var party = ctx.Party;
        var count = 0;
        for (var i = 0; i < party.Count; i++)
        {
            if (party[i].Health.IsDead == dead) count++;
        }
        return count;
    }

    private static double LowestHealthPercent(SimulationContext ctx) =>
        PartyTargets.LeastHealth(ctx) is { } least ? HealthPercent(least) : 0.0;

    private static double MeanHealthPercent(SimulationContext ctx)
    {
        var party = ctx.Party;
        var sum = 0.0;
        var living = 0;
        for (var i = 0; i < party.Count; i++)
        {
            if (party[i].Health.IsDead) continue;
            sum += HealthPercent(party[i]);
            living++;
        }
        return living == 0 ? 0.0 : sum / living;
    }

    private static double PartyDeficit(SimulationContext ctx)
    {
        var party = ctx.Party;
        var sum = 0.0;
        for (var i = 0; i < party.Count; i++)
        {
            if (!party[i].Health.IsDead) sum += Deficit(party[i]);
        }
        return sum;
    }

    private static double RoleHealthPercent(SimulationContext ctx, Role role)
    {
        var party = ctx.Party;
        for (var i = 0; i < party.Count; i++)
        {
            if (!party[i].Health.IsDead && party[i].Spec.Role == role) return HealthPercent(party[i]);
        }
        return FullHealthPercent;
    }

    private static int CountBelow(SimulationContext ctx, int percent)
    {
        var party = ctx.Party;
        var count = 0;
        for (var i = 0; i < party.Count; i++)
        {
            if (!party[i].Health.IsDead && HealthPercent(party[i]) < percent) count++;
        }
        return count;
    }

    public sealed record IncomingDamageValue(AplNumberedValue Value, Func<SimulationContext, PartyMember?> Member, bool BeforeAbsorbs, bool Percent)
    {
        public double At(SimulationContext ctx, SimTime time, SimTime window) => Read(Member(ctx), BeforeAbsorbs, Percent, time, window);

        public SimTime Leaves(SimulationContext ctx, SimTime window) =>
            Member(ctx) is { } member ? History(member, BeforeAbsorbs).Leaves(ctx.CurrentTime, window) : SimTime.Infinite;

        internal static double Read(PartyMember? member, bool beforeAbsorbs, bool percent, SimTime time, SimTime window)
        {
            if (member == null) return 0.0;
            var taken = History(member, beforeAbsorbs).Taken(time, window);
            if (!percent) return taken;
            var max = member.Health.Max;
            return max > 0 ? Percentage.PerFraction * taken / max : 0.0;
        }

        private static DamageTakenHistory History(PartyMember member, bool beforeAbsorbs) => beforeAbsorbs ? member.HitHistory : member.DamageHistory;
    }

    public static PartyMember? LivingTank(SimulationContext ctx)
    {
        var party = ctx.Party;
        for (var i = 0; i < party.Count; i++)
        {
            if (!party[i].Health.IsDead && party[i].Spec.Role == Role.Tank) return party[i];
        }
        return null;
    }

    public static IReadOnlyList<IncomingDamageValue> IncomingDamageValues { get; } = BuildIncomingDamageValues();

    private static List<IncomingDamageValue> BuildIncomingDamageValues()
    {
        IncomingDamageMember[] members =
        [
            new("", "", "the hero", ctx => ctx.HeroMember),
            new(MemberScope + ".", "Member ", "the party member", MemberOf),
            new(TankPrefix, "Tank ", "the first living party member with the tank role", LivingTank),
        ];
        var number = AplNumberedValue.Number;
        var values = new List<IncomingDamageValue>();
        foreach (var (prefix, label, whose, member) in members)
        {
            var none = prefix == TankPrefix ? " 0 if no tank is alive." : "";
            void Add(string name, string suffix, string title, string description, bool beforeAbsorbs, bool percent)
            {
                var capitalized = label.Length == 0 ? title : label + char.ToLowerInvariant(title[0]) + title[1..];
                values.Add(new(new(prefix + name, suffix, IncomingDamageExampleSeconds, new(capitalized, description + none),
                    (_, ctx, s) => IncomingDamageValue.Read(member(ctx), beforeAbsorbs, percent, ctx.CurrentTime, SimTime.FromSeconds(s))),
                    member, beforeAbsorbs, percent));
            }
            Add(IncomingDamagePrefix, SecondsSuffix, $"Damage taken in the last {number} s",
                $"The health {whose} lost to enemy hits in the last {number} seconds, after mitigation and absorbs. {number} is a whole number of seconds. A hit leaves the value {number} seconds after it lands.",
                beforeAbsorbs: false, percent: false);
            Add(IncomingDamagePrefix, SecondsPercentSuffix, $"Damage taken in the last {number} s %",
                $"The health {whose} lost to enemy hits in the last {number} seconds, in percent of its maximum health. {number} is a whole number of seconds.",
                beforeAbsorbs: false, percent: true);
            Add(IncomingHitsPrefix, SecondsSuffix, $"Hits taken in the last {number} s",
                $"The damage of the enemy hits on {whose} in the last {number} seconds, after mitigation and before absorbs: the health lost and the absorbed part. {number} is a whole number of seconds. A hit leaves the value {number} seconds after it lands.",
                beforeAbsorbs: true, percent: false);
            Add(IncomingHitsPrefix, SecondsPercentSuffix, $"Hits taken in the last {number} s %",
                $"The damage of the enemy hits on {whose} in the last {number} seconds before absorbs, in percent of its maximum health. {number} is a whole number of seconds.",
                beforeAbsorbs: true, percent: true);
        }
        return values;
    }

    public static IncomingDamageValue? IncomingDamageOf(AplNumberedValue value) =>
        IncomingDamageValues.FirstOrDefault(v => ReferenceEquals(v.Value, value));

    public static AplNumberedValue PartyBelow { get; } = new("party.below.", "", 50,
        new($"Party members under {AplNumberedValue.Number}% health",
            $"The number of living party members, the hero included, with health under {AplNumberedValue.Number}% of their maximum health. {AplNumberedValue.Number} is a whole number."),
        (_, ctx, n) => CountBelow(ctx, n));

    public static IReadOnlyList<AplNumberedValue> Numbered { get; } = [.. IncomingDamageValues.Select(v => v.Value), PartyBelow];

    public static AplNumberedPath? NumberedOf(string path)
    {
        foreach (var value in Numbered)
        {
            if (value.NumberOf(path) is { } number) return new AplNumberedPath(value, number);
        }
        return null;
    }

    public static AplDoc? NamedDoc(string path) =>
        Named.TryGetValue(path, out var named) ? named.Doc : NumberedOf(path) is { } numbered ? numbered.Value.DocOf(numbered.Number) : null;

    public static PartyMember MemberOf(SimulationContext ctx) => ctx.AplMember ?? ctx.HeroMember;

    public static double Gcd(Hero hero, SimTime now) => hero.GlobalCooldownSeconds / (1.0 + hero.GetHaste(now));

    internal static BoundAura.AuraProperty AuraPropertyOf(string property) =>
        AuraProperties.TryGetValue(property, out var described) ? described.Value : BoundAura.AuraProperty.Up;

    public static bool IsRefreshable(TargetEffect? aura, SimTime now) =>
        aura is not { } effect || (effect.ExpiresAt != SimTime.Infinite && (effect.ExpiresAt - now).TotalSeconds < RefreshableFraction * effect.Duration.TotalSeconds);

    internal static BoundCooldown.CooldownProperty CooldownPropertyOf(string property) =>
        CooldownProperties.TryGetValue(property, out var described) ? described.Value : BoundCooldown.CooldownProperty.Ready;

    public const string ChannelTicksProperty = "ticks";
    public const string ChannelSecondsProperty = "after_sec";
    public const string ChannelPercentProperty = "after_pct";

    public static double ChannelPercent(ActiveChannel channel, SimTime time) =>
        Percentage.PerFraction * (time - channel.Ticks.Start).TotalSeconds / (channel.Ticks.End - channel.Ticks.Start).TotalSeconds;

    public static ActiveChannel? ChannelOf(Hero hero, Ability? ability) =>
        ability != null && hero.CurrentChannel is { } channel && channel.Ability == ability ? channel : null;

    public static AplDoc ResourceCurrent { get; } = new("Current", "The current amount of the resource.");

    public static AplDoc ResourceDeficit { get; } = new("Deficit", "The maximum amount of the resource minus its current amount.");

    public static AplDoc? PropertyDoc(string scope, string property) => scope switch
    {
        BuffScope => AuraProperties.GetValueOrDefault(property)?.Doc,
        DebuffScope or DotScope => PickedDoc(property) ?? AuraProperties.GetValueOrDefault(property)?.Doc,
        CooldownScope => CooldownProperties.GetValueOrDefault(property)?.Doc,
        ActionScope => ActionProperties.GetValueOrDefault(property)?.Doc,
        ChannelScope => ChannelProperties.GetValueOrDefault(property),
        MemberScope => MemberValues.GetValueOrDefault(property)?.Doc,
        MemberBuffScope => MemberAuraProperties.Contains(property) ? AuraProperties[property].Doc : null,
        _ => null,
    };

    private static AplDoc? PickedDoc(string property)
    {
        var parts = property.Split('.');
        if (parts.Length != PickPropertyParts || PickOf(parts[0]) is not { } pick || !PickedProperties.Contains(parts[1])) return null;
        var which = pick == TargetEffectPick.Oldest ? OldestPick : NewestPick;
        var applied = pick == TargetEffectPick.Oldest ? "first" : "last";
        var doc = AuraProperties[parts[1]].Doc;
        return new AplDoc($"{doc.Label} ({which})",
            $"{doc.Description} The value reads the application applied {applied}, for a debuff whose every application runs on its own (Engulfing Flames). For any other debuff, the same value as {parts[1]}.");
    }

    public static TargetEffectPick? PickOf(string word) => word switch
    {
        OldestPick => TargetEffectPick.Oldest,
        NewestPick => TargetEffectPick.Newest,
        _ => null,
    };

    public static AplDoc? ActionValueDoc(string path)
    {
        if (OfAction(path, ActionAbility) is not { } scoped) return null;
        var parts = new PropertyExpression(scoped);
        return PropertyDoc(parts.Scope!, parts.Property!) is { } doc ? new AplDoc(doc.Label, $"The same value as {scoped}. {doc.Description}") : null;
    }

    private const string ActionAbility = "<this action>";

    public string PropertyPath { get; }

    public string? Scope { get; }
    public string? Name { get; }
    public string? Property { get; }
    public TargetEffectPick Pick { get; }
    public AplEnemyAggregate? Aggregate { get; }

    public bool IsEnemyAggregate => Aggregate != null && Scope == DebuffScope && Property == AplEnemyAggregates.Property && Pick == TargetEffectPick.All;

    public PropertyExpression(string propertyPath)
    {
        var path = propertyPath.Trim().ToLowerInvariant();
        var colon = path.IndexOf(':');
        if (colon > 0 && AplEnemyAggregates.ByPrefix.TryGetValue(path[..colon], out var aggregate))
        {
            Aggregate = aggregate;
            path = path[(colon + 1)..].Trim();
        }
        path = AplPaths.Migrate(path);
        PropertyPath = Aggregate is { } prefix ? $"{prefix.Prefix()}:{path}" : path;
        var parts = path.Split('.');
        if (parts.Length == MemberBuffPathParts && parts[0] == MemberScope && parts[1] == BuffScope)
        {
            (Scope, Name, Property) = (MemberBuffScope, parts[MemberBuffNamePart], parts[MemberBuffPropertyPart]);
        }
        else if (parts.Length >= NamedPathParts && parts[0] == MemberScope)
        {
            (Scope, Property) = (MemberScope, string.Join('.', parts[1..]));
        }
        else if (parts.Length == PickedPathParts && parts[0] is DotScope or DebuffScope && PickOf(parts[PickPart]) is { } pick)
        {
            (Scope, Name, Pick, Property) = (DebuffScope, parts[1], pick, parts[PickedPropertyPart]);
        }
        else if (parts.Length >= PropertyPathParts && parts[0] == DotScope)
        {
            (Scope, Name, Property) = (DebuffScope, parts[1], parts[PropertyPart]);
        }
        else if (parts.Length >= PropertyPathParts && Scopes.ContainsKey(parts[0]))
        {
            (Scope, Name, Property) = (parts[0], parts[1], parts[PropertyPart]);
        }
        else if (parts.Length == NamedPathParts && (BuildScopes.ContainsKey(parts[0]) || parts[0] is VariableScope or ActiveDotScope or PrevScope or PrevGcdScope))
        {
            (Scope, Name) = (parts[0], parts[1]);
        }
    }

    public string ResourceName
    {
        get
        {
            var path = PropertyPath.StartsWith(ResourcePrefix) ? PropertyPath[ResourcePrefix.Length..] : PropertyPath;
            return IsDeficit ? path[..^DeficitSuffix.Length] : path;
        }
    }

    public bool IsDeficit => PropertyPath.EndsWith(DeficitSuffix, StringComparison.Ordinal);

    public bool Evaluate(Hero hero, SimulationContext ctx)
    {
        return EvaluateNumeric(hero, ctx) != 0.0;
    }

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Hero, BoundExpression> _bound = new();

    public double EvaluateNumeric(Hero hero, SimulationContext ctx) => _bound.GetValue(hero, owner => BoundExpression.Bind(this, owner)).EvaluateNumeric(ctx);

    internal static double RemainsAcross(SimTime? expiresAt, AplEnemyAggregate aggregate, SimTime time) => expiresAt switch
    {
        null => aggregate == AplEnemyAggregate.Min ? double.MaxValue : 0.0,
        { } expiry when expiry == SimTime.Infinite => double.MaxValue,
        { } expiry => (expiry - time).TotalSeconds,
    };

    public static Func<Ability?, SimTime, double> ActionProperty(string property) =>
        ActionProperties.GetValueOrDefault(property)?.Value ?? ((_, _) => 0.0);

    public static string? OfAction(string path, string ability) =>
        ActionValues.TryGetValue(path, out var scoped) ? scoped(ability) : null;

    public override string ToString() => PropertyPath;
}

public class UnaryOpExpression : IAplExpression
{
    public UnaryOperator Operator { get; }
    public IAplExpression Operand { get; }

    public UnaryOpExpression(UnaryOperator unaryOperator, IAplExpression operand)
    {
        Operator = unaryOperator;
        Operand = operand;
    }

    public bool Evaluate(Hero hero, SimulationContext ctx)
    {
        return Operator switch
        {
            UnaryOperator.Not => !Operand.Evaluate(hero, ctx),
            UnaryOperator.Minus => Operand.EvaluateNumeric(hero, ctx) != 0.0,
            _ => throw new InvalidOperationException($"Unsupported APL unary operator: '{Operator}'")
        };
    }

    public double EvaluateNumeric(Hero hero, SimulationContext ctx)
    {
        return Operator switch
        {
            UnaryOperator.Not => Operand.Evaluate(hero, ctx) ? 0.0 : 1.0,
            UnaryOperator.Minus => -Operand.EvaluateNumeric(hero, ctx),
            _ => throw new InvalidOperationException($"Unsupported APL unary operator: '{Operator}'")
        };
    }

    public override string ToString() => $"{Operator.Symbol()}({Operand})";
}

public class GroupExpression(IAplExpression inner) : IAplExpression
{
    public IAplExpression Inner { get; } = inner;

    public bool Evaluate(Hero hero, SimulationContext ctx) => Inner.Evaluate(hero, ctx);

    public double EvaluateNumeric(Hero hero, SimulationContext ctx) => Inner.EvaluateNumeric(hero, ctx);

    public override string ToString() => Inner.ToString()!;
}

public class BinaryOpExpression : IAplExpression
{
    public IAplExpression Left { get; init; }
    public IAplExpression Right { get; init; }
    public BinaryOperator Operator { get; init; }

    public BinaryOpExpression(IAplExpression left, BinaryOperator binaryOperator, IAplExpression right)
    {
        Left = left;
        Operator = binaryOperator;
        Right = right;
    }

    public bool Evaluate(Hero hero, SimulationContext ctx)
    {
        return Operator switch
        {
            BinaryOperator.And => Left.Evaluate(hero, ctx) && Right.Evaluate(hero, ctx),
            BinaryOperator.Or => Left.Evaluate(hero, ctx) || Right.Evaluate(hero, ctx),
            BinaryOperator.Less => Left.EvaluateNumeric(hero, ctx) < Right.EvaluateNumeric(hero, ctx),
            BinaryOperator.LessEqual => Left.EvaluateNumeric(hero, ctx) <= Right.EvaluateNumeric(hero, ctx),
            BinaryOperator.Greater => Left.EvaluateNumeric(hero, ctx) > Right.EvaluateNumeric(hero, ctx),
            BinaryOperator.GreaterEqual => Left.EvaluateNumeric(hero, ctx) >= Right.EvaluateNumeric(hero, ctx),
            BinaryOperator.Equal => Math.Abs(Left.EvaluateNumeric(hero, ctx) - Right.EvaluateNumeric(hero, ctx)) < Tolerance.AplEquality,
            BinaryOperator.NotEqual => Math.Abs(Left.EvaluateNumeric(hero, ctx) - Right.EvaluateNumeric(hero, ctx)) >= Tolerance.AplEquality,
            BinaryOperator.Add or BinaryOperator.Subtract or BinaryOperator.Multiply or BinaryOperator.Divide or BinaryOperator.Modulo =>
                EvaluateNumeric(hero, ctx) != 0.0,
            _ => throw new InvalidOperationException($"Unsupported APL binary operator: '{Operator}'")
        };
    }

    public double EvaluateNumeric(Hero hero, SimulationContext ctx)
    {
        switch (Operator)
        {
            case BinaryOperator.Add or BinaryOperator.Subtract or BinaryOperator.Multiply or BinaryOperator.Divide or BinaryOperator.Modulo:
                var left = Left.EvaluateNumeric(hero, ctx);
                var right = Right.EvaluateNumeric(hero, ctx);
                return Operator switch
                {
                    BinaryOperator.Add => left + right,
                    BinaryOperator.Subtract => left - right,
                    BinaryOperator.Multiply => left * right,
                    BinaryOperator.Divide => right == 0.0 ? 0.0 : left / right,
                    _ => right == 0.0 ? 0.0 : left % right
                };
            default:
                return Evaluate(hero, ctx) ? 1.0 : 0.0;
        }
    }

    public override string ToString() => $"({Left} {Operator.Symbol()} {Right})";
}
