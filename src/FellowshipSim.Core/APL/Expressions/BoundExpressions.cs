namespace FellowshipSim.Core.APL.Expressions;

public abstract class BoundExpression
{
    public abstract bool Evaluate(SimulationContext ctx);
    public abstract double EvaluateNumeric(SimulationContext ctx);

    internal abstract SimTime Until(SimulationContext ctx);

    internal virtual TimeCurve Curve(SimulationContext ctx) => TimeCurve.Constant(EvaluateNumeric(ctx));

    internal virtual bool IsLevel(SimulationContext ctx) => true;

    internal abstract double NumericAt(SimulationContext ctx, SimTime time);

    internal virtual bool EvaluateAt(SimulationContext ctx, SimTime time) => NumericAt(ctx, time) != 0.0;

    public virtual SimTime NextChange(SimulationContext ctx)
    {
        if (IsLevel(ctx)) return Crossing.Later(ctx.CurrentTime, Until(ctx));
        var curve = Curve(ctx);
        return Crossing.First(ctx, this, Until(ctx), curve.Numerator, curve.Denominator);
    }

    public static BoundExpression Bind(IAplExpression expression, Hero hero) => Bind(expression, hero, null);

    internal static BoundExpression Bind(IAplExpression expression, Hero hero, BoundVariables? variables) => expression switch
    {
        ConstantExpression c => new BoundConstant(c.Value),
        GroupExpression g => Bind(g.Inner, hero, variables),
        UnaryOpExpression { Operator: UnaryOperator.Not } u => new BoundNot(Bind(u.Operand, hero, variables)),
        UnaryOpExpression { Operator: UnaryOperator.Minus } u => new BoundMinus(Bind(u.Operand, hero, variables)),
        BinaryOpExpression b => new BoundBinary(Bind(b.Left, hero, variables), b.Operator, Bind(b.Right, hero, variables)),
        FunctionExpression f => new BoundFunction(f.Function, f.Arguments.Select(a => Bind(a, hero, variables)).ToArray()),
        PropertyExpression p => BindProperty(p, hero, variables),
        _ => throw new ArgumentException($"Unsupported APL expression: '{expression}'", nameof(expression)),
    };

    private static BoundExpression BindProperty(PropertyExpression p, Hero hero, BoundVariables? variables)
    {
        if (p.Aggregate is { } aggregate) return p.IsEnemyAggregate ? new BoundEnemyAggregate(hero, string.Intern(p.Name!), aggregate) : new BoundConstant(0.0);
        if (p.PropertyPath == "time") return new BoundTime();
        if (p.PropertyPath == "target.cast.remains") return new BoundCastRemains();
        if (PropertyExpression.Countdowns.TryGetValue(p.PropertyPath, out var end)) return new BoundCountdown(end);
        if (p.PropertyPath == PropertyExpression.AbsorbValue) return new BoundAbsorb(member: false);
        if (PropertyExpression.Named.TryGetValue(p.PropertyPath, out var named)) return new BoundNamed(hero, named.Value);
        if (PropertyExpression.NumberedOf(p.PropertyPath) is { } numbered)
        {
            var (value, n) = numbered;
            if (PropertyExpression.IncomingDamageOf(value) is { } incoming) return new BoundIncomingDamage(incoming, SimTime.FromSeconds(n));
            return new BoundNamed(hero, (h, ctx) => value.Value(h, ctx, n));
        }
        if (hero.FindResource(p.ResourceName) is { } resource)
        {
            var state = hero.Resources.Get(resource);
            return p.IsDeficit ? new BoundResourceDeficit(state) : new BoundResource(state);
        }
        switch (p.Scope)
        {
            case PropertyExpression.BuffScope:
                return new BoundAura(hero, debuff: false, string.Intern(p.Name!), BoundAura.PropertyOf(p.Property!));
            case PropertyExpression.DebuffScope:
                return new BoundAura(hero, debuff: true, string.Intern(p.Name!), BoundAura.PropertyOf(p.Property!), p.Pick);
            case PropertyExpression.CooldownScope:
                return BoundCooldown.For(hero, AplNames.FindAbility(hero, p.Name!), p.Name!, p.Property!);
            case PropertyExpression.ActionScope:
                var ability = AplNames.FindAbility(hero, p.Name!);
                var read = PropertyExpression.ActionProperty(p.Property!);
                return new BoundNamed(hero, (_, ctx) => read(ability, ctx.CurrentTime));
            case PropertyExpression.ChannelScope:
                var channeled = AplNames.FindAbility(hero, p.Name!);
                if (channeled == null) return new BoundConstant(0.0);
                return p.Property == PropertyExpression.ChannelTicksProperty ? new BoundChannelTicks(hero, channeled)
                    : p.Property is PropertyExpression.ChannelSecondsProperty or PropertyExpression.ChannelPercentProperty
                        ? new BoundChannelTime(hero, channeled, percent: p.Property == PropertyExpression.ChannelPercentProperty)
                        : new BoundConstant(0.0);
            case PropertyExpression.PrevScope:
                return AplNames.FindAbility(hero, p.Name!) is { } previous ? new BoundPrevious(previous) : new BoundConstant(0.0);
            case PropertyExpression.PrevGcdScope:
                return AplNames.FindAbility(hero, p.Name!) is { } previousGcd ? new BoundPreviousGcd(previousGcd) : new BoundConstant(0.0);
            case PropertyExpression.ActiveDotScope:
                return new BoundActiveDot(hero, string.Intern(p.Name!));
            case PropertyExpression.VariableScope:
                return variables != null ? new BoundVariable(variables.Slot(p.Name!)) : new BoundConstant(0.0);
            case PropertyExpression.MemberScope:
                if (p.Property == PropertyExpression.AbsorbValue) return new BoundAbsorb(member: true);
                return PropertyExpression.MemberValues.TryGetValue(p.Property!, out var memberValue)
                    ? new BoundMemberValue(memberValue.Value)
                    : new BoundConstant(0.0);
            case PropertyExpression.MemberBuffScope:
                return new BoundMemberAura(p.Name!, remains: p.Property == "remains");
            case { } scope when PropertyExpression.BuildScopes.TryGetValue(scope, out var has):
                return new BoundConstant(has.Value(hero, p.Name!) ? 1.0 : 0.0);
            default:
                return new BoundConstant(0.0);
        }
    }
}

internal readonly struct TimeCurve(double[] numerator, double[] denominator)
{
    public double[] Numerator { get; } = numerator;
    public double[] Denominator { get; } = denominator;

    public static TimeCurve Constant(double value) => new([value], [1.0]);

    public static TimeCurve Line(double value, double perMillisecond) => new([value, perMillisecond], [1.0]);

    public bool IsConstant => Polynomial.Degree(Numerator) <= 0 && Polynomial.Degree(Denominator) <= 0;

    public static TimeCurve operator -(TimeCurve a) => new(Polynomial.Scale(a.Numerator, -1.0), a.Denominator);

    public static TimeCurve operator +(TimeCurve a, TimeCurve b) => new(
        Polynomial.Add(Polynomial.Multiply(a.Numerator, b.Denominator), Polynomial.Multiply(b.Numerator, a.Denominator)),
        Polynomial.Multiply(a.Denominator, b.Denominator));

    public static TimeCurve operator -(TimeCurve a, TimeCurve b) => a + -b;

    public static TimeCurve operator *(TimeCurve a, TimeCurve b) =>
        new(Polynomial.Multiply(a.Numerator, b.Numerator), Polynomial.Multiply(a.Denominator, b.Denominator));

    public static TimeCurve operator /(TimeCurve a, TimeCurve b) =>
        new(Polynomial.Multiply(a.Numerator, b.Denominator), Polynomial.Multiply(a.Denominator, b.Numerator));

    public double[] NumeratorLess(double value) => Polynomial.Add(Numerator, Polynomial.Scale(Denominator, -value));
}

internal static class Polynomial
{
    public static int Degree(double[] p)
    {
        int degree = p.Length - 1;
        while (degree >= 0 && p[degree] == 0.0) degree--;
        return degree;
    }

    public static double[] Add(double[] a, double[] b)
    {
        var sum = new double[Math.Max(a.Length, b.Length)];
        for (int i = 0; i < a.Length; i++) sum[i] += a[i];
        for (int i = 0; i < b.Length; i++) sum[i] += b[i];
        return sum;
    }

    public static double[] Scale(double[] p, double factor)
    {
        var scaled = new double[p.Length];
        for (int i = 0; i < p.Length; i++) scaled[i] = p[i] * factor;
        return scaled;
    }

    public static double[] Multiply(double[] a, double[] b)
    {
        var product = new double[a.Length + b.Length - 1];
        for (int i = 0; i < a.Length; i++)
        {
            for (int j = 0; j < b.Length; j++) product[i + j] += a[i] * b[j];
        }
        return product;
    }

    public static double Evaluate(double[] p, double x)
    {
        double value = 0.0;
        for (int i = p.Length - 1; i >= 0; i--) value = value * x + p[i];
        return value;
    }

    private static double[] Derivative(double[] p)
    {
        if (p.Length <= 1) return [0.0];
        var derivative = new double[p.Length - 1];
        for (int i = 1; i < p.Length; i++) derivative[i - 1] = p[i] * i;
        return derivative;
    }

    public static void Roots(double[] p, double low, double high, List<double> roots)
    {
        int degree = Degree(p);
        if (degree <= 0) return;
        double bound = 0.0;
        for (int i = 0; i < degree; i++) bound = Math.Max(bound, Math.Abs(p[i] / p[degree]));
        high = Math.Min(high, 1.0 + bound);
        low = Math.Max(low, -1.0 - bound);
        if (!(low < high)) return;
        if (degree == 1)
        {
            double root = -p[0] / p[1];
            if (root > low && root < high) roots.Add(root);
            return;
        }
        var turns = new List<double>();
        Roots(Derivative(p), low, high, turns);
        turns.Sort();
        turns.Add(high);
        double a = low, fa = Evaluate(p, low);
        foreach (double b in turns)
        {
            double fb = Evaluate(p, b);
            if (fb == 0.0) roots.Add(b);
            else if (fa != 0.0 && (fa < 0.0) != (fb < 0.0)) roots.Add(Halve(p, a, fa, b));
            (a, fa) = (b, fb);
        }
    }

    private static double Halve(double[] p, double a, double fa, double b)
    {
        for (int i = 0; i < 200 && b - a > 1e-6; i++)
        {
            double middle = 0.5 * (a + b);
            double fm = Evaluate(p, middle);
            if (fm == 0.0) return middle;
            if ((fm < 0.0) == (fa < 0.0)) (a, fa) = (middle, fm);
            else b = middle;
        }
        return 0.5 * (a + b);
    }
}

internal static class Crossing
{
    public static SimTime First(SimulationContext ctx, BoundExpression expression, SimTime until, params ReadOnlySpan<double[]> polynomials)
    {
        var now = ctx.CurrentTime;
        var limit = Later(now, until);
        var roots = new List<double>();
        foreach (var p in polynomials) Polynomial.Roots(p, -3.0, limit.Milliseconds - (double)now.Milliseconds, roots);
        if (roots.Count == 0) return limit;
        roots.Sort();
        bool current = expression.Evaluate(ctx);
        foreach (double root in roots)
        {
            if (FirstAround(now, limit, root, ms => expression.EvaluateAt(ctx, ms) != current) is { } changed) return changed;
        }
        return limit;
    }

    public static SimTime? FirstAround(SimTime now, SimTime limit, double root, Func<SimTime, bool> changed)
    {
        double at = now.Milliseconds + root;
        if (at - 2 >= limit.Milliseconds) return null;
        for (long ms = Math.Max(now.Milliseconds + 1, (long)Math.Floor(at) - 2); ms < limit.Milliseconds && ms <= (long)Math.Ceiling(at) + 2; ms++)
        {
            var time = SimTime.FromMilliseconds(ms);
            if (changed(time)) return time;
        }
        return null;
    }

    public static SimTime Next(SimTime time) => SimTime.FromMilliseconds(time.Milliseconds + 1);

    public static SimTime Later(SimTime now, SimTime time) => time > now ? time : Next(now);

    public static SimTime Earlier(SimTime a, SimTime b) => a < b ? a : b;
}

internal abstract class BoundNumeric : BoundExpression
{
    public sealed override bool Evaluate(SimulationContext ctx) => EvaluateNumeric(ctx) != 0.0;
}

internal abstract class BoundEventValue : BoundNumeric
{
    internal sealed override SimTime Until(SimulationContext ctx) => SimTime.Infinite;
    internal sealed override double NumericAt(SimulationContext ctx, SimTime time) => EvaluateNumeric(ctx);
    public sealed override SimTime NextChange(SimulationContext ctx) => SimTime.Infinite;
}

internal sealed class BoundConstant(double value) : BoundExpression
{
    public override bool Evaluate(SimulationContext ctx) => Math.Abs(value) > 0.00001;
    public override double EvaluateNumeric(SimulationContext ctx) => value;
    internal override SimTime Until(SimulationContext ctx) => SimTime.Infinite;
    internal override double NumericAt(SimulationContext ctx, SimTime time) => value;
    internal override bool EvaluateAt(SimulationContext ctx, SimTime time) => Evaluate(ctx);
    public override SimTime NextChange(SimulationContext ctx) => SimTime.Infinite;
}

internal sealed class BoundNamed(Hero hero, Func<Hero, SimulationContext, double> read) : BoundEventValue
{
    public override double EvaluateNumeric(SimulationContext ctx) => read(hero, ctx);
}

internal sealed class BoundResource(ResourceState state) : BoundEventValue
{
    public override double EvaluateNumeric(SimulationContext ctx) => state.Current;
}

internal sealed class BoundResourceDeficit(ResourceState state) : BoundEventValue
{
    public override double EvaluateNumeric(SimulationContext ctx) => state.Max - state.Current;
}

internal sealed class BoundTime : BoundNumeric
{
    public override double EvaluateNumeric(SimulationContext ctx) => ctx.CurrentTime.TotalSeconds;
    internal override SimTime Until(SimulationContext ctx) => SimTime.Infinite;
    internal override bool IsLevel(SimulationContext ctx) => false;
    internal override TimeCurve Curve(SimulationContext ctx) => TimeCurve.Line(EvaluateNumeric(ctx), 0.001);
    internal override double NumericAt(SimulationContext ctx, SimTime time) => time.TotalSeconds;
}

internal sealed class BoundCountdown(Func<SimulationContext, SimTime> end) : BoundNumeric
{
    public override double EvaluateNumeric(SimulationContext ctx) => PropertyExpression.SecondsUntil(ctx, end(ctx));
    internal override SimTime Until(SimulationContext ctx) => end(ctx);
    internal override bool IsLevel(SimulationContext ctx) => end(ctx) == SimTime.Infinite;
    internal override TimeCurve Curve(SimulationContext ctx) =>
        IsLevel(ctx) ? TimeCurve.Constant(PropertyExpression.NeverIn) : TimeCurve.Line(EvaluateNumeric(ctx), -0.001);
    internal override double NumericAt(SimulationContext ctx, SimTime time)
    {
        var at = end(ctx);
        return at == SimTime.Infinite ? PropertyExpression.NeverIn : (at - time).TotalSeconds;
    }
}

internal sealed class BoundCastRemains : BoundNumeric
{
    public override double EvaluateNumeric(SimulationContext ctx) => PropertyExpression.CastRemains(ctx, ctx.CurrentTime);
    internal override SimTime Until(SimulationContext ctx) =>
        ctx.Player.CurrentTarget is { IsCasting: true } target ? target.CastEnd : SimTime.Infinite;
    internal override bool IsLevel(SimulationContext ctx) => ctx.Player.CurrentTarget is not { IsCasting: true };
    internal override TimeCurve Curve(SimulationContext ctx) =>
        IsLevel(ctx) ? TimeCurve.Constant(0.0) : TimeCurve.Line(EvaluateNumeric(ctx), -0.001);
    internal override double NumericAt(SimulationContext ctx, SimTime time) => PropertyExpression.CastRemains(ctx, time);
}

internal sealed class BoundChannelTicks(Hero hero, Ability ability) : BoundEventValue
{
    public override double EvaluateNumeric(SimulationContext ctx) =>
        PropertyExpression.ChannelOf(hero, ability) is { } channel ? channel.Ticks.TicksFired : 0.0;
}

internal sealed class BoundChannelTime(Hero hero, Ability ability, bool percent) : BoundNumeric
{
    public override double EvaluateNumeric(SimulationContext ctx) => NumericAt(ctx, ctx.CurrentTime);

    internal override SimTime Until(SimulationContext ctx) =>
        PropertyExpression.ChannelOf(hero, ability) is { } channel ? channel.Ticks.End : SimTime.Infinite;

    internal override bool IsLevel(SimulationContext ctx) => PropertyExpression.ChannelOf(hero, ability) == null;

    internal override TimeCurve Curve(SimulationContext ctx)
    {
        if (PropertyExpression.ChannelOf(hero, ability) is not { } channel) return TimeCurve.Constant(0.0);
        double perMillisecond = percent ? 100.0 / (channel.Ticks.End - channel.Ticks.Start).Milliseconds : 0.001;
        return TimeCurve.Line(EvaluateNumeric(ctx), perMillisecond);
    }

    internal override double NumericAt(SimulationContext ctx, SimTime time)
    {
        if (PropertyExpression.ChannelOf(hero, ability) is not { } channel) return 0.0;
        return percent ? PropertyExpression.ChannelPercent(channel, time) : (time - channel.Ticks.Start).TotalSeconds;
    }
}

internal sealed class BoundVariables
{
    private readonly Dictionary<string, BoundVariableSlot> _slots = new();

    public BoundVariableSlot Slot(string name) =>
        _slots.TryGetValue(name, out var slot) ? slot : _slots[name] = new BoundVariableSlot();

    public IEnumerable<KeyValuePair<string, BoundVariableSlot>> Slots => _slots;
}

internal sealed class BoundVariableSlot
{
    private SimulationContext? _fight;
    private double _value;

    public double Default { get; set; }

    public double Read(SimulationContext ctx) => ctx == _fight ? _value : Default;

    public void Write(SimulationContext ctx, double value) => (_fight, _value) = (ctx, value);
}

internal sealed class BoundVariable(BoundVariableSlot slot) : BoundEventValue
{
    public override double EvaluateNumeric(SimulationContext ctx) => slot.Read(ctx);
}

internal sealed class BoundAura(Hero hero, bool debuff, string slug, BoundAura.AuraProperty property, TargetEffectPick pick = TargetEffectPick.All)
    : BoundNumeric
{
    public enum AuraProperty { Up, Down, Stack, AtMaxStacks, Remains, Refreshable }

    public static AuraProperty PropertyOf(string name) => name switch
    {
        "down" => AuraProperty.Down,
        "stack" or "react" => AuraProperty.Stack,
        "refreshable" => AuraProperty.Refreshable,
        "at_max_stacks" => AuraProperty.AtMaxStacks,
        "remains" => AuraProperty.Remains,
        _ => AuraProperty.Up,
    };

    public override double EvaluateNumeric(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        return Read(Find(ctx, now), now);
    }

    private TargetEffect? Find(SimulationContext ctx, SimTime now) => Find(ctx, now, out _);

    private AuraSearch _search;

    private TargetEffect? Find(SimulationContext ctx, SimTime now, out SimTime seenGainAt)
    {
        seenGainAt = SimTime.Infinite;
        if (!debuff)
        {
            if (_search.Find(hero.Auras, slug, now) is not { } aura) return null;
            seenGainAt = aura.SeenGainAt(now, ctx.ProcReactionTime);
            return aura.Seen(now, ctx.ProcReactionTime);
        }
        var target = ctx.Player.CurrentTarget;
        return target == null ? null : AuraLookup.On(hero, target, slug, now, pick, ref _search);
    }

    private double Read(TargetEffect? aura, SimTime now) => property switch
    {
        AuraProperty.Up => aura != null ? 1.0 : 0.0,
        AuraProperty.Down => aura == null ? 1.0 : 0.0,
        AuraProperty.Stack => aura?.Stacks ?? 0,
        AuraProperty.AtMaxStacks => aura is { } a && a.Stacks >= a.MaxStacks ? 1.0 : 0.0,
        AuraProperty.Refreshable => PropertyExpression.IsRefreshable(aura, now) ? 1.0 : 0.0,
        _ => aura is not { } r ? 0.0 : r.ExpiresAt == SimTime.Infinite ? double.MaxValue : (r.ExpiresAt - now).TotalSeconds,
    };

    internal override SimTime Until(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        var seen = Find(ctx, now, out var seenGainAt);
        return Crossing.Earlier(seenGainAt, UntilSeen(seen, now));
    }

    private SimTime UntilSeen(TargetEffect? seen, SimTime now)
    {
        if (seen is not { } aura) return SimTime.Infinite;
        if (property == AuraProperty.Refreshable && aura.ExpiresAt != SimTime.Infinite)
        {
            double window = aura.ExpiresAt.Milliseconds - PropertyExpression.RefreshableFraction * aura.Duration.Milliseconds;
            var refreshable = SimTime.FromMilliseconds((long)Math.Floor(window) + 1);
            if (refreshable > now) return refreshable;
        }
        return aura.ExpiresAt;
    }

    internal override bool IsLevel(SimulationContext ctx) =>
        property != AuraProperty.Remains || Find(ctx, ctx.CurrentTime) is not { } aura || aura.ExpiresAt == SimTime.Infinite;

    internal override TimeCurve Curve(SimulationContext ctx) =>
        property == AuraProperty.Remains && Find(ctx, ctx.CurrentTime) is { } aura && aura.ExpiresAt != SimTime.Infinite
            ? TimeCurve.Line(EvaluateNumeric(ctx), -0.001)
            : TimeCurve.Constant(EvaluateNumeric(ctx));

    internal override double NumericAt(SimulationContext ctx, SimTime time)
    {
        var aura = Find(ctx, ctx.CurrentTime);
        return Read(aura is { } a && time >= a.ExpiresAt ? null : aura, time);
    }
}

internal sealed class BoundPrevious(Ability ability) : BoundEventValue
{
    public override double EvaluateNumeric(SimulationContext ctx) => ctx.PreviousCast == ability ? 1.0 : 0.0;
}

internal sealed class BoundPreviousGcd(Ability ability) : BoundEventValue
{
    public override double EvaluateNumeric(SimulationContext ctx) => ctx.PreviousGcdCast == ability ? 1.0 : 0.0;
}

internal sealed class BoundActiveDot(Hero hero, string slug) : BoundNumeric
{
    public override double EvaluateNumeric(SimulationContext ctx) => NumericAt(ctx, ctx.CurrentTime);

    internal override SimTime Until(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        var first = SimTime.Infinite;
        var enemies = ctx.ActiveEnemies;
        for (int i = 0; i < enemies.Count; i++)
        {
            if (AuraLookup.On(hero, enemies[i], slug, now) is { } effect && effect.ExpiresAt < first) first = effect.ExpiresAt;
        }
        return first;
    }

    internal override double NumericAt(SimulationContext ctx, SimTime time)
    {
        var now = ctx.CurrentTime;
        int count = 0;
        var enemies = ctx.ActiveEnemies;
        for (int i = 0; i < enemies.Count; i++)
        {
            if (AuraLookup.On(hero, enemies[i], slug, now) is { } effect && time < effect.ExpiresAt) count++;
        }
        return count;
    }
}

internal sealed class BoundEnemyAggregate(Hero hero, string slug, AplEnemyAggregate aggregate) : BoundNumeric
{
    public override double EvaluateNumeric(SimulationContext ctx) => NumericAt(ctx, ctx.CurrentTime);

    private SimTime? Expiry(SimulationContext ctx) => AuraLookup.ExpiryAcross(hero, ctx, slug, aggregate, ctx.CurrentTime);

    internal override SimTime Until(SimulationContext ctx) => Expiry(ctx) ?? SimTime.Infinite;

    internal override bool IsLevel(SimulationContext ctx) => Expiry(ctx) is not { } expiry || expiry == SimTime.Infinite;

    internal override TimeCurve Curve(SimulationContext ctx) =>
        IsLevel(ctx) ? TimeCurve.Constant(EvaluateNumeric(ctx)) : TimeCurve.Line(EvaluateNumeric(ctx), -0.001);

    internal override double NumericAt(SimulationContext ctx, SimTime time) =>
        PropertyExpression.RemainsAcross(Expiry(ctx), aggregate, time);
}

internal sealed class BoundCooldown : BoundNumeric
{
    private enum CooldownProperty { Ready, Remains, Charges, ChargesFractional, Duration, FullRechargeTime }

    private readonly Hero _hero;
    private readonly Ability? _ability;
    private readonly string _name;
    private readonly CooldownProperty _property;
    private CooldownState? _state;
    private int _version = -1;

    private BoundCooldown(Hero hero, Ability? ability, string name, CooldownProperty property) =>
        (_hero, _ability, _name, _property) = (hero, ability, name, property);

    public static BoundCooldown For(Hero hero, Ability? ability, string slug, string property) =>
        new(hero, ability, ability?.Name ?? slug, property switch
        {
            "remains" => CooldownProperty.Remains,
            "charges" => CooldownProperty.Charges,
            "charges_fractional" => CooldownProperty.ChargesFractional,
            "duration" => CooldownProperty.Duration,
            "full_recharge_time" => CooldownProperty.FullRechargeTime,
            _ => CooldownProperty.Ready,
        });

    private CooldownState? State()
    {
        if (_version != _hero.CooldownsVersion)
        {
            _hero.Cooldowns.TryGetValue(_name, out _state);
            _version = _hero.CooldownsVersion;
        }
        return _state;
    }

    public override double EvaluateNumeric(SimulationContext ctx) => NumericAt(ctx, ctx.CurrentTime);

    internal override SimTime Until(SimulationContext ctx) =>
        State() is { } state && state.ChargesAt(ctx.CurrentTime) < state.MaxCharges ? state.NextChargeAt : SimTime.Infinite;

    private bool Falls(SimulationContext ctx) => State() is { } state && state.NextChargeAt > ctx.CurrentTime && _property switch
    {
        CooldownProperty.Remains => state.ChargesAt(ctx.CurrentTime) == 0,
        CooldownProperty.FullRechargeTime => state.ChargesAt(ctx.CurrentTime) < state.MaxCharges,
        _ => false,
    };

    private bool Rises(SimulationContext ctx) => _property == CooldownProperty.ChargesFractional && State() is { } state
        && state.RechargePerSecond(ctx.CurrentTime) > 0.0;

    internal override bool IsLevel(SimulationContext ctx) => !Falls(ctx) && !Rises(ctx);

    internal override TimeCurve Curve(SimulationContext ctx) =>
        Falls(ctx) ? TimeCurve.Line(EvaluateNumeric(ctx), -0.001)
        : Rises(ctx) ? TimeCurve.Line(EvaluateNumeric(ctx), 0.001 * State()!.RechargePerSecond(ctx.CurrentTime))
        : TimeCurve.Constant(EvaluateNumeric(ctx));

    internal override double NumericAt(SimulationContext ctx, SimTime time)
    {
        var state = State();
        var now = ctx.CurrentTime;
        return _property switch
        {
            CooldownProperty.Ready => state == null || state.ChargesAt(now) > 0 ? 1.0 : 0.0,
            CooldownProperty.Remains => state != null && state.ChargesAt(now) == 0 ? Math.Max(0.0, (state.NextChargeAt - time).TotalSeconds) : 0.0,
            CooldownProperty.Duration => _ability?.Cooldown.TotalSeconds ?? 0.0,
            CooldownProperty.ChargesFractional => state != null ? state.ChargesAt(now) + state.RechargedPart(now, time) : _ability?.MaxCharges ?? 1,
            CooldownProperty.FullRechargeTime => state != null && state.ChargesAt(now) < state.MaxCharges
                ? Math.Max(0.0, (state.NextChargeAt - time).TotalSeconds) + (state.MaxCharges - state.ChargesAt(now) - 1) * (_ability?.Cooldown.TotalSeconds ?? 0.0)
                : 0.0,
            _ => state != null ? state.ChargesAt(now) : _ability?.MaxCharges ?? 1,
        };
    }
}

internal sealed class BoundNot(BoundExpression operand) : BoundExpression
{
    public override bool Evaluate(SimulationContext ctx) => !operand.Evaluate(ctx);
    public override double EvaluateNumeric(SimulationContext ctx) => operand.Evaluate(ctx) ? 0.0 : 1.0;
    internal override SimTime Until(SimulationContext ctx) => operand.NextChange(ctx);
    internal override double NumericAt(SimulationContext ctx, SimTime time) => operand.EvaluateAt(ctx, time) ? 0.0 : 1.0;
    internal override bool EvaluateAt(SimulationContext ctx, SimTime time) => !operand.EvaluateAt(ctx, time);
    public override SimTime NextChange(SimulationContext ctx) => operand.NextChange(ctx);
}

internal sealed class BoundMinus(BoundExpression operand) : BoundExpression
{
    public override bool Evaluate(SimulationContext ctx) => operand.EvaluateNumeric(ctx) != 0.0;
    public override double EvaluateNumeric(SimulationContext ctx) => -operand.EvaluateNumeric(ctx);
    internal override SimTime Until(SimulationContext ctx) => operand.Until(ctx);
    internal override TimeCurve Curve(SimulationContext ctx) => -operand.Curve(ctx);
    internal override bool IsLevel(SimulationContext ctx) => operand.IsLevel(ctx);
    internal override double NumericAt(SimulationContext ctx, SimTime time) => -operand.NumericAt(ctx, time);
    internal override bool EvaluateAt(SimulationContext ctx, SimTime time) => operand.NumericAt(ctx, time) != 0.0;
}

internal sealed class BoundBinary(BoundExpression left, BinaryOperator op, BoundExpression right) : BoundExpression
{
    public override bool Evaluate(SimulationContext ctx) => op switch
    {
        BinaryOperator.And => left.Evaluate(ctx) && right.Evaluate(ctx),
        BinaryOperator.Or => left.Evaluate(ctx) || right.Evaluate(ctx),
        BinaryOperator.Less => left.EvaluateNumeric(ctx) < right.EvaluateNumeric(ctx),
        BinaryOperator.LessEqual => left.EvaluateNumeric(ctx) <= right.EvaluateNumeric(ctx),
        BinaryOperator.Greater => left.EvaluateNumeric(ctx) > right.EvaluateNumeric(ctx),
        BinaryOperator.GreaterEqual => left.EvaluateNumeric(ctx) >= right.EvaluateNumeric(ctx),
        BinaryOperator.Equal => Math.Abs(left.EvaluateNumeric(ctx) - right.EvaluateNumeric(ctx)) < 0.0001,
        BinaryOperator.NotEqual => Math.Abs(left.EvaluateNumeric(ctx) - right.EvaluateNumeric(ctx)) >= 0.0001,
        _ => EvaluateNumeric(ctx) != 0.0,
    };

    public override double EvaluateNumeric(SimulationContext ctx)
    {
        switch (op)
        {
            case BinaryOperator.Add or BinaryOperator.Subtract or BinaryOperator.Multiply or BinaryOperator.Divide or BinaryOperator.Modulo:
                double l = left.EvaluateNumeric(ctx);
                double r = right.EvaluateNumeric(ctx);
                return Arithmetic(l, r);
            default:
                return Evaluate(ctx) ? 1.0 : 0.0;
        }
    }

    private bool IsArithmetic => op is BinaryOperator.Add or BinaryOperator.Subtract or BinaryOperator.Multiply or BinaryOperator.Divide or BinaryOperator.Modulo;

    private bool IsComparison => op is BinaryOperator.Less or BinaryOperator.LessEqual or BinaryOperator.Greater
        or BinaryOperator.GreaterEqual or BinaryOperator.Equal or BinaryOperator.NotEqual;

    private double Arithmetic(double l, double r) => op switch
    {
        BinaryOperator.Add => l + r,
        BinaryOperator.Subtract => l - r,
        BinaryOperator.Multiply => l * r,
        BinaryOperator.Divide => r == 0.0 ? 0.0 : l / r,
        _ => r == 0.0 ? 0.0 : l % r
    };

    internal override SimTime Until(SimulationContext ctx)
    {
        if (!IsArithmetic) return NextChange(ctx);
        var now = ctx.CurrentTime;
        var until = Crossing.Earlier(left.Until(ctx), right.Until(ctx));
        if (op is not (BinaryOperator.Divide or BinaryOperator.Modulo)) return until;
        var divisor = right.Curve(ctx);
        if (right.EvaluateNumeric(ctx) == 0.0) return divisor.IsConstant ? until : Crossing.Earlier(until, Crossing.Next(now));
        if (op == BinaryOperator.Divide) return until;
        var dividend = left.Curve(ctx);
        double whole = Math.Truncate(left.EvaluateNumeric(ctx) / right.EvaluateNumeric(ctx));
        var roots = new List<double>();
        double span = Crossing.Later(now, until).Milliseconds - (double)now.Milliseconds;
        for (double k = whole - 1; k <= whole + 1; k++) Polynomial.Roots((dividend - TimeCurve.Constant(k) * divisor).Numerator, 0.0, span, roots);
        Polynomial.Roots(divisor.Numerator, 0.0, span, roots);
        foreach (double root in roots)
        {
            until = Crossing.Earlier(until, Crossing.Later(now, SimTime.FromMilliseconds(now.Milliseconds + (long)Math.Floor(root))));
        }
        return until;
    }

    internal override bool IsLevel(SimulationContext ctx) => !IsArithmetic || (left.IsLevel(ctx) && right.IsLevel(ctx));

    internal override TimeCurve Curve(SimulationContext ctx)
    {
        if (!IsArithmetic) return TimeCurve.Constant(EvaluateNumeric(ctx));
        var l = left.Curve(ctx);
        var r = right.Curve(ctx);
        if (op is BinaryOperator.Divide or BinaryOperator.Modulo && right.EvaluateNumeric(ctx) == 0.0) return TimeCurve.Constant(0.0);
        return op switch
        {
            BinaryOperator.Add => l + r,
            BinaryOperator.Subtract => l - r,
            BinaryOperator.Multiply => l * r,
            BinaryOperator.Divide => l / r,
            _ => l - TimeCurve.Constant(Math.Truncate(left.EvaluateNumeric(ctx) / right.EvaluateNumeric(ctx))) * r,
        };
    }

    internal override double NumericAt(SimulationContext ctx, SimTime time) =>
        IsArithmetic ? Arithmetic(left.NumericAt(ctx, time), right.NumericAt(ctx, time)) : EvaluateAt(ctx, time) ? 1.0 : 0.0;

    internal override bool EvaluateAt(SimulationContext ctx, SimTime time) => op switch
    {
        BinaryOperator.And => left.EvaluateAt(ctx, time) && right.EvaluateAt(ctx, time),
        BinaryOperator.Or => left.EvaluateAt(ctx, time) || right.EvaluateAt(ctx, time),
        BinaryOperator.Less => left.NumericAt(ctx, time) < right.NumericAt(ctx, time),
        BinaryOperator.LessEqual => left.NumericAt(ctx, time) <= right.NumericAt(ctx, time),
        BinaryOperator.Greater => left.NumericAt(ctx, time) > right.NumericAt(ctx, time),
        BinaryOperator.GreaterEqual => left.NumericAt(ctx, time) >= right.NumericAt(ctx, time),
        BinaryOperator.Equal => Math.Abs(left.NumericAt(ctx, time) - right.NumericAt(ctx, time)) < 0.0001,
        BinaryOperator.NotEqual => Math.Abs(left.NumericAt(ctx, time) - right.NumericAt(ctx, time)) >= 0.0001,
        _ => NumericAt(ctx, time) != 0.0,
    };

    public override SimTime NextChange(SimulationContext ctx)
    {
        if (op is BinaryOperator.And or BinaryOperator.Or) return Crossing.Earlier(left.NextChange(ctx), right.NextChange(ctx));
        if (!IsComparison) return base.NextChange(ctx);
        var until = Crossing.Earlier(left.Until(ctx), right.Until(ctx));
        if (left.IsLevel(ctx) && right.IsLevel(ctx)) return Crossing.Later(ctx.CurrentTime, until);
        var difference = left.Curve(ctx) - right.Curve(ctx);
        return op is BinaryOperator.Equal or BinaryOperator.NotEqual
            ? Crossing.First(ctx, this, until, difference.NumeratorLess(-0.0001), difference.NumeratorLess(0.0001), difference.Denominator)
            : Crossing.First(ctx, this, until, difference.Numerator, difference.Denominator);
    }
}
