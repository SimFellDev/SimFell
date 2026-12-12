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
        ConstantExpression constant => new BoundConstant(constant.Value),
        GroupExpression group => Bind(group.Inner, hero, variables),
        UnaryOpExpression { Operator: UnaryOperator.Not } negation => new BoundNot(Bind(negation.Operand, hero, variables)),
        UnaryOpExpression { Operator: UnaryOperator.Minus } minus => new BoundMinus(Bind(minus.Operand, hero, variables)),
        BinaryOpExpression binary => new BoundBinary(Bind(binary.Left, hero, variables), binary.Operator, Bind(binary.Right, hero, variables)),
        FunctionExpression call => new BoundFunction(call.Function, call.Arguments.Select(a => Bind(a, hero, variables)).ToArray()),
        PropertyExpression property => BindProperty(property, hero, variables),
        _ => throw new ArgumentException($"Unsupported APL expression: '{expression}'", nameof(expression)),
    };

    private static BoundExpression BindProperty(PropertyExpression property, Hero hero, BoundVariables? variables)
    {
        if (property.Aggregate is { } aggregate) return property.IsEnemyAggregate ? new BoundEnemyAggregate(hero, AuraName.Of(property.Name!), aggregate) : new BoundConstant(0.0);
        if (property.PropertyPath == PropertyExpression.TimeValue) return new BoundTime();
        if (property.PropertyPath == PropertyExpression.TargetCastRemainsValue) return new BoundCastRemains();
        if (PropertyExpression.Countdowns.TryGetValue(property.PropertyPath, out var end)) return new BoundCountdown(end);
        if (property.PropertyPath == PropertyExpression.AbsorbValue) return new BoundAbsorb(member: false);
        if (PropertyExpression.Named.TryGetValue(property.PropertyPath, out var named)) return new BoundNamed(hero, named.Value);
        if (PropertyExpression.NumberedOf(property.PropertyPath) is { } numbered)
        {
            var (value, number) = numbered;
            if (PropertyExpression.IncomingDamageOf(value) is { } incoming) return new BoundIncomingDamage(incoming, SimTime.FromSeconds(number));
            return new BoundNamed(hero, (h, ctx) => value.Value(h, ctx, number));
        }
        if (hero.FindResource(property.ResourceName) is { } resource)
        {
            var state = hero.Resources.Get(resource);
            return property.IsDeficit ? new BoundResourceDeficit(state) : new BoundResource(state);
        }
        switch (property.Scope)
        {
            case PropertyExpression.BuffScope:
                return new BoundAura(hero, debuff: false, AuraName.Of(property.Name!), PropertyExpression.AuraPropertyOf(property.Property!));
            case PropertyExpression.DebuffScope:
                return new BoundAura(hero, debuff: true, AuraName.Of(property.Name!), PropertyExpression.AuraPropertyOf(property.Property!), property.Pick);
            case PropertyExpression.CooldownScope:
                return BoundCooldown.For(hero, AplNames.FindAbility(hero, property.Name!), property.Property!);
            case PropertyExpression.ActionScope:
                var ability = AplNames.FindAbility(hero, property.Name!);
                var read = PropertyExpression.ActionProperty(property.Property!);
                return new BoundNamed(hero, (_, ctx) => read(ability, ctx.CurrentTime));
            case PropertyExpression.ChannelScope:
                var channeled = AplNames.FindAbility(hero, property.Name!);
                if (channeled == null) return new BoundConstant(0.0);
                return property.Property == PropertyExpression.ChannelTicksProperty ? new BoundChannelTicks(hero, channeled)
                    : property.Property is PropertyExpression.ChannelSecondsProperty or PropertyExpression.ChannelPercentProperty
                        ? new BoundChannelTime(hero, channeled, percent: property.Property == PropertyExpression.ChannelPercentProperty)
                        : new BoundConstant(0.0);
            case PropertyExpression.PrevScope:
                return AplNames.FindAbility(hero, property.Name!) is { } previous ? new BoundPrevious(previous) : new BoundConstant(0.0);
            case PropertyExpression.PrevGcdScope:
                return AplNames.FindAbility(hero, property.Name!) is { } previousGcd ? new BoundPreviousGcd(previousGcd) : new BoundConstant(0.0);
            case PropertyExpression.ActiveDotScope:
                return new BoundActiveDot(hero, AuraName.Of(property.Name!));
            case PropertyExpression.VariableScope:
                return variables != null ? new BoundVariable(variables.Slot(property.Name!)) : new BoundConstant(0.0);
            case PropertyExpression.MemberScope:
                if (property.Property == PropertyExpression.AbsorbValue) return new BoundAbsorb(member: true);
                return PropertyExpression.MemberValues.TryGetValue(property.Property!, out var memberValue)
                    ? new BoundMemberValue(memberValue.Value)
                    : new BoundConstant(0.0);
            case PropertyExpression.MemberBuffScope:
                return new BoundMemberAura(AuraName.Of(property.Name!), remains: property.Property == PropertyExpression.RemainsProperty);
            case { } scope when PropertyExpression.BuildScopes.TryGetValue(scope, out var has):
                return new BoundConstant(has.Value(hero, property.Name!) ? 1.0 : 0.0);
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

    public static TimeCurve operator -(TimeCurve curve) => new(Polynomial.Scale(curve.Numerator, -1.0), curve.Denominator);

    public static TimeCurve operator +(TimeCurve left, TimeCurve right) => new(
        Polynomial.Add(Polynomial.Multiply(left.Numerator, right.Denominator), Polynomial.Multiply(right.Numerator, left.Denominator)),
        Polynomial.Multiply(left.Denominator, right.Denominator));

    public static TimeCurve operator -(TimeCurve left, TimeCurve right) => left + -right;

    public static TimeCurve operator *(TimeCurve left, TimeCurve right) =>
        new(Polynomial.Multiply(left.Numerator, right.Numerator), Polynomial.Multiply(left.Denominator, right.Denominator));

    public static TimeCurve operator /(TimeCurve left, TimeCurve right) =>
        new(Polynomial.Multiply(left.Numerator, right.Denominator), Polynomial.Multiply(left.Denominator, right.Numerator));

    public double[] NumeratorLess(double value) => Polynomial.Add(Numerator, Polynomial.Scale(Denominator, -value));
}

internal static class Polynomial
{
    private const int HalvingSteps = 200;

    private const double LeastHalvingWidth = 1e-6;

    public static int Degree(double[] coefficients)
    {
        var degree = coefficients.Length - 1;
        while (degree >= 0 && coefficients[degree] == 0.0) degree--;
        return degree;
    }

    public static double[] Add(double[] first, double[] second)
    {
        var sum = new double[Math.Max(first.Length, second.Length)];
        for (var i = 0; i < first.Length; i++) sum[i] += first[i];
        for (var i = 0; i < second.Length; i++) sum[i] += second[i];
        return sum;
    }

    public static double[] Scale(double[] coefficients, double factor)
    {
        var scaled = new double[coefficients.Length];
        for (var i = 0; i < coefficients.Length; i++) scaled[i] = coefficients[i] * factor;
        return scaled;
    }

    public static double[] Multiply(double[] first, double[] second)
    {
        var product = new double[first.Length + second.Length - 1];
        for (var i = 0; i < first.Length; i++)
        {
            for (var j = 0; j < second.Length; j++) product[i + j] += first[i] * second[j];
        }
        return product;
    }

    public static double Evaluate(double[] coefficients, double offset)
    {
        var value = 0.0;
        for (var i = coefficients.Length - 1; i >= 0; i--) value = value * offset + coefficients[i];
        return value;
    }

    private static double[] Derivative(double[] coefficients)
    {
        if (coefficients.Length <= 1) return [0.0];
        var derivative = new double[coefficients.Length - 1];
        for (var i = 1; i < coefficients.Length; i++) derivative[i - 1] = coefficients[i] * i;
        return derivative;
    }

    public static void Roots(double[] coefficients, double low, double high, List<double> roots)
    {
        var degree = Degree(coefficients);
        if (degree <= 0) return;
        var bound = 0.0;
        for (var i = 0; i < degree; i++) bound = Math.Max(bound, Math.Abs(coefficients[i] / coefficients[degree]));
        high = Math.Min(high, 1.0 + bound);
        low = Math.Max(low, -1.0 - bound);
        if (!(low < high)) return;
        if (degree == 1)
        {
            var root = -coefficients[0] / coefficients[1];
            if (root > low && root < high) roots.Add(root);
            return;
        }
        var turns = new List<double>();
        Roots(Derivative(coefficients), low, high, turns);
        turns.Sort();
        turns.Add(high);
        var start = low;
        var startValue = Evaluate(coefficients, low);
        foreach (var turn in turns)
        {
            var turnValue = Evaluate(coefficients, turn);
            if (turnValue == 0.0) roots.Add(turn);
            else if (startValue != 0.0 && (startValue < 0.0) != (turnValue < 0.0)) roots.Add(Halve(coefficients, start, startValue, turn));
            (start, startValue) = (turn, turnValue);
        }
    }

    private static double Halve(double[] coefficients, double low, double lowValue, double high)
    {
        for (var i = 0; i < HalvingSteps && high - low > LeastHalvingWidth; i++)
        {
            var middle = 0.5 * (low + high);
            var middleValue = Evaluate(coefficients, middle);
            if (middleValue == 0.0) return middle;
            if ((middleValue < 0.0) == (lowValue < 0.0)) (low, lowValue) = (middle, middleValue);
            else high = middle;
        }
        return 0.5 * (low + high);
    }
}

internal static class Crossing
{
    public const double SearchStartMilliseconds = -3.0;

    public const int RootWindowMilliseconds = 2;

    public static SimTime First(SimulationContext ctx, BoundExpression expression, SimTime until, params ReadOnlySpan<double[]> polynomials)
    {
        var now = ctx.CurrentTime;
        var limit = Later(now, until);
        var roots = new List<double>();
        foreach (var polynomial in polynomials) Polynomial.Roots(polynomial, SearchStartMilliseconds, limit.Milliseconds - (double)now.Milliseconds, roots);
        if (roots.Count == 0) return limit;
        roots.Sort();
        var current = expression.Evaluate(ctx);
        foreach (var root in roots)
        {
            if (FirstAround(now, limit, root, ms => expression.EvaluateAt(ctx, ms) != current) is { } changed) return changed;
        }
        return limit;
    }

    public static SimTime? FirstAround(SimTime now, SimTime limit, double root, Func<SimTime, bool> changed)
    {
        var at = now.Milliseconds + root;
        if (at - RootWindowMilliseconds >= limit.Milliseconds) return null;
        for (var ms = Math.Max(now.Milliseconds + 1, (long)Math.Floor(at) - RootWindowMilliseconds); ms < limit.Milliseconds && ms <= (long)Math.Ceiling(at) + RootWindowMilliseconds; ms++)
        {
            var time = SimTime.FromMilliseconds(ms);
            if (changed(time)) return time;
        }
        return null;
    }

    public static SimTime Next(SimTime time) => SimTime.FromMilliseconds(time.Milliseconds + 1);

    public static SimTime Later(SimTime now, SimTime time) => time > now ? time : Next(now);

    public static SimTime Earlier(SimTime first, SimTime second) => first < second ? first : second;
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
    public override bool Evaluate(SimulationContext ctx) => Math.Abs(value) > Tolerance.AplTruth;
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
    internal override TimeCurve Curve(SimulationContext ctx) => TimeCurve.Line(EvaluateNumeric(ctx), SimTime.SecondsPerMillisecond);
    internal override double NumericAt(SimulationContext ctx, SimTime time) => time.TotalSeconds;
}

internal sealed class BoundCountdown(Func<SimulationContext, SimTime> end) : BoundNumeric
{
    public override double EvaluateNumeric(SimulationContext ctx) => PropertyExpression.SecondsUntil(ctx, end(ctx));
    internal override SimTime Until(SimulationContext ctx) => end(ctx);
    internal override bool IsLevel(SimulationContext ctx) => end(ctx) == SimTime.Infinite;
    internal override TimeCurve Curve(SimulationContext ctx) =>
        IsLevel(ctx) ? TimeCurve.Constant(PropertyExpression.NeverIn) : TimeCurve.Line(EvaluateNumeric(ctx), -SimTime.SecondsPerMillisecond);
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
        IsLevel(ctx) ? TimeCurve.Constant(0.0) : TimeCurve.Line(EvaluateNumeric(ctx), -SimTime.SecondsPerMillisecond);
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
        var perMillisecond = percent ? Percentage.PerFraction / (channel.Ticks.End - channel.Ticks.Start).Milliseconds : SimTime.SecondsPerMillisecond;
        return TimeCurve.Line(EvaluateNumeric(ctx), perMillisecond);
    }

    internal override double NumericAt(SimulationContext ctx, SimTime time)
    {
        if (PropertyExpression.ChannelOf(hero, ability) is not { } channel) return 0.0;
        return percent ? PropertyExpression.ChannelPercent(channel, time) : (time - channel.Ticks.Start).TotalSeconds;
    }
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

internal sealed class BoundAura(Hero hero, bool debuff, AuraName name, BoundAura.AuraProperty property, TargetEffectPick pick = TargetEffectPick.All)
    : BoundNumeric
{
    public enum AuraProperty { Up, Down, Stack, AtMaxStacks, Remains, Refreshable }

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
            if (_search.Find(hero.Auras, name, now) is not { } aura) return null;
            seenGainAt = aura.SeenGainAt(now, ctx.ProcReactionTime);
            return aura.Seen(now, ctx.ProcReactionTime);
        }
        var target = ctx.Player.CurrentTarget;
        return target == null ? null : AuraLookup.On(hero, target, name, now, pick, ref _search);
    }

    private double Read(TargetEffect? aura, SimTime now) => property switch
    {
        AuraProperty.Up => aura != null ? 1.0 : 0.0,
        AuraProperty.Down => aura == null ? 1.0 : 0.0,
        AuraProperty.Stack => aura?.Stacks ?? 0,
        AuraProperty.AtMaxStacks => aura is { } effect && effect.Stacks >= effect.MaxStacks ? 1.0 : 0.0,
        AuraProperty.Refreshable => PropertyExpression.IsRefreshable(aura, now) ? 1.0 : 0.0,
        _ => aura is not { } effect ? 0.0 : effect.ExpiresAt == SimTime.Infinite ? double.MaxValue : (effect.ExpiresAt - now).TotalSeconds,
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
            var window = aura.ExpiresAt.Milliseconds - PropertyExpression.RefreshableFraction * aura.Duration.Milliseconds;
            var refreshable = SimTime.FromMilliseconds((long)Math.Floor(window) + 1);
            if (refreshable > now) return refreshable;
        }
        return aura.ExpiresAt;
    }

    internal override bool IsLevel(SimulationContext ctx) =>
        property != AuraProperty.Remains || Find(ctx, ctx.CurrentTime) is not { } aura || aura.ExpiresAt == SimTime.Infinite;

    internal override TimeCurve Curve(SimulationContext ctx) =>
        property == AuraProperty.Remains && Find(ctx, ctx.CurrentTime) is { } aura && aura.ExpiresAt != SimTime.Infinite
            ? TimeCurve.Line(EvaluateNumeric(ctx), -SimTime.SecondsPerMillisecond)
            : TimeCurve.Constant(EvaluateNumeric(ctx));

    internal override double NumericAt(SimulationContext ctx, SimTime time)
    {
        var aura = Find(ctx, ctx.CurrentTime);
        return Read(aura is { } effect && time >= effect.ExpiresAt ? null : aura, time);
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

internal sealed class BoundActiveDot(Hero hero, AuraName name) : BoundNumeric
{
    public override double EvaluateNumeric(SimulationContext ctx) => NumericAt(ctx, ctx.CurrentTime);

    internal override SimTime Until(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        var first = SimTime.Infinite;
        var enemies = ctx.ActiveEnemies;
        for (var i = 0; i < enemies.Count; i++)
        {
            if (AuraLookup.On(hero, enemies[i], name, now) is { } effect && effect.ExpiresAt < first) first = effect.ExpiresAt;
        }
        return first;
    }

    internal override double NumericAt(SimulationContext ctx, SimTime time)
    {
        var now = ctx.CurrentTime;
        var count = 0;
        var enemies = ctx.ActiveEnemies;
        for (var i = 0; i < enemies.Count; i++)
        {
            if (AuraLookup.On(hero, enemies[i], name, now) is { } effect && time < effect.ExpiresAt) count++;
        }
        return count;
    }
}

internal sealed class BoundEnemyAggregate(Hero hero, AuraName name, AplEnemyAggregate aggregate) : BoundNumeric
{
    public override double EvaluateNumeric(SimulationContext ctx) => NumericAt(ctx, ctx.CurrentTime);

    private SimTime? Expiry(SimulationContext ctx) => AuraLookup.ExpiryAcross(hero, ctx, name, aggregate, ctx.CurrentTime);

    internal override SimTime Until(SimulationContext ctx) => Expiry(ctx) ?? SimTime.Infinite;

    internal override bool IsLevel(SimulationContext ctx) => Expiry(ctx) is not { } expiry || expiry == SimTime.Infinite;

    internal override TimeCurve Curve(SimulationContext ctx) =>
        IsLevel(ctx) ? TimeCurve.Constant(EvaluateNumeric(ctx)) : TimeCurve.Line(EvaluateNumeric(ctx), -SimTime.SecondsPerMillisecond);

    internal override double NumericAt(SimulationContext ctx, SimTime time) =>
        PropertyExpression.RemainsAcross(Expiry(ctx), aggregate, time);
}

internal sealed class BoundCooldown(Hero hero, Ability ability, BoundCooldown.CooldownProperty property) : BoundNumeric
{
    public enum CooldownProperty { Ready, Remains, Charges, ChargesFractional, Duration, FullRechargeTime }

    private readonly Hero _hero = hero;
    private readonly Ability _ability = ability;
    private readonly CooldownProperty _property = property;
    private CooldownState? _state;
    private int _version = -1;

    public static BoundExpression For(Hero hero, Ability? ability, string property)
    {
        var read = PropertyExpression.CooldownPropertyOf(property);
        if (ability != null) return new BoundCooldown(hero, ability, read);
        return new BoundConstant(read is CooldownProperty.Ready or CooldownProperty.Charges or CooldownProperty.ChargesFractional ? 1.0 : 0.0);
    }

    private CooldownState? State()
    {
        if (_version != _hero.CooldownsVersion)
        {
            _state = _hero.FindCooldown(_ability);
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
        Falls(ctx) ? TimeCurve.Line(EvaluateNumeric(ctx), -SimTime.SecondsPerMillisecond)
        : Rises(ctx) ? TimeCurve.Line(EvaluateNumeric(ctx), SimTime.SecondsPerMillisecond * State()!.RechargePerSecond(ctx.CurrentTime))
        : TimeCurve.Constant(EvaluateNumeric(ctx));

    internal override double NumericAt(SimulationContext ctx, SimTime time)
    {
        var state = State();
        var now = ctx.CurrentTime;
        return _property switch
        {
            CooldownProperty.Ready => state == null || state.ChargesAt(now) > 0 ? 1.0 : 0.0,
            CooldownProperty.Remains => state != null && state.ChargesAt(now) == 0 ? Math.Max(0.0, (state.NextChargeAt - time).TotalSeconds) : 0.0,
            CooldownProperty.Duration => _ability.Cooldown.TotalSeconds,
            CooldownProperty.ChargesFractional => state != null ? state.ChargesAt(now) + state.RechargedPart(now, time) : _ability.MaxCharges,
            CooldownProperty.FullRechargeTime => state != null && state.ChargesAt(now) < state.MaxCharges
                ? Math.Max(0.0, (state.NextChargeAt - time).TotalSeconds) + (state.MaxCharges - state.ChargesAt(now) - 1) * _ability.Cooldown.TotalSeconds
                : 0.0,
            _ => state != null ? state.ChargesAt(now) : _ability.MaxCharges,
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

internal sealed class BoundBinary(BoundExpression left, BinaryOperator binaryOperator, BoundExpression right) : BoundExpression
{
    public override bool Evaluate(SimulationContext ctx) => binaryOperator switch
    {
        BinaryOperator.And => left.Evaluate(ctx) && right.Evaluate(ctx),
        BinaryOperator.Or => left.Evaluate(ctx) || right.Evaluate(ctx),
        BinaryOperator.Less => left.EvaluateNumeric(ctx) < right.EvaluateNumeric(ctx),
        BinaryOperator.LessEqual => left.EvaluateNumeric(ctx) <= right.EvaluateNumeric(ctx),
        BinaryOperator.Greater => left.EvaluateNumeric(ctx) > right.EvaluateNumeric(ctx),
        BinaryOperator.GreaterEqual => left.EvaluateNumeric(ctx) >= right.EvaluateNumeric(ctx),
        BinaryOperator.Equal => Math.Abs(left.EvaluateNumeric(ctx) - right.EvaluateNumeric(ctx)) < Tolerance.AplEquality,
        BinaryOperator.NotEqual => Math.Abs(left.EvaluateNumeric(ctx) - right.EvaluateNumeric(ctx)) >= Tolerance.AplEquality,
        _ => EvaluateNumeric(ctx) != 0.0,
    };

    public override double EvaluateNumeric(SimulationContext ctx)
    {
        switch (binaryOperator)
        {
            case BinaryOperator.Add or BinaryOperator.Subtract or BinaryOperator.Multiply or BinaryOperator.Divide or BinaryOperator.Modulo:
                var leftValue = left.EvaluateNumeric(ctx);
                var rightValue = right.EvaluateNumeric(ctx);
                return Arithmetic(leftValue, rightValue);
            default:
                return Evaluate(ctx) ? 1.0 : 0.0;
        }
    }

    private bool IsArithmetic => binaryOperator is BinaryOperator.Add or BinaryOperator.Subtract or BinaryOperator.Multiply or BinaryOperator.Divide or BinaryOperator.Modulo;

    private bool IsComparison => binaryOperator is BinaryOperator.Less or BinaryOperator.LessEqual or BinaryOperator.Greater
        or BinaryOperator.GreaterEqual or BinaryOperator.Equal or BinaryOperator.NotEqual;

    private double Arithmetic(double leftValue, double rightValue) => binaryOperator switch
    {
        BinaryOperator.Add => leftValue + rightValue,
        BinaryOperator.Subtract => leftValue - rightValue,
        BinaryOperator.Multiply => leftValue * rightValue,
        BinaryOperator.Divide => rightValue == 0.0 ? 0.0 : leftValue / rightValue,
        _ => rightValue == 0.0 ? 0.0 : leftValue % rightValue
    };

    internal override SimTime Until(SimulationContext ctx)
    {
        if (!IsArithmetic) return NextChange(ctx);
        var now = ctx.CurrentTime;
        var until = Crossing.Earlier(left.Until(ctx), right.Until(ctx));
        if (binaryOperator is not (BinaryOperator.Divide or BinaryOperator.Modulo)) return until;
        var divisor = right.Curve(ctx);
        if (right.EvaluateNumeric(ctx) == 0.0) return divisor.IsConstant ? until : Crossing.Earlier(until, Crossing.Next(now));
        if (binaryOperator == BinaryOperator.Divide) return until;
        var dividend = left.Curve(ctx);
        var whole = Math.Truncate(left.EvaluateNumeric(ctx) / right.EvaluateNumeric(ctx));
        var roots = new List<double>();
        var span = Crossing.Later(now, until).Milliseconds - (double)now.Milliseconds;
        for (var k = whole - 1; k <= whole + 1; k++) Polynomial.Roots((dividend - TimeCurve.Constant(k) * divisor).Numerator, 0.0, span, roots);
        Polynomial.Roots(divisor.Numerator, 0.0, span, roots);
        foreach (var root in roots)
        {
            until = Crossing.Earlier(until, Crossing.Later(now, SimTime.FromMilliseconds(now.Milliseconds + (long)Math.Floor(root))));
        }
        return until;
    }

    internal override bool IsLevel(SimulationContext ctx) => !IsArithmetic || (left.IsLevel(ctx) && right.IsLevel(ctx));

    internal override TimeCurve Curve(SimulationContext ctx)
    {
        if (!IsArithmetic) return TimeCurve.Constant(EvaluateNumeric(ctx));
        var leftCurve = left.Curve(ctx);
        var rightCurve = right.Curve(ctx);
        if (binaryOperator is BinaryOperator.Divide or BinaryOperator.Modulo && right.EvaluateNumeric(ctx) == 0.0) return TimeCurve.Constant(0.0);
        return binaryOperator switch
        {
            BinaryOperator.Add => leftCurve + rightCurve,
            BinaryOperator.Subtract => leftCurve - rightCurve,
            BinaryOperator.Multiply => leftCurve * rightCurve,
            BinaryOperator.Divide => leftCurve / rightCurve,
            _ => leftCurve - TimeCurve.Constant(Math.Truncate(left.EvaluateNumeric(ctx) / right.EvaluateNumeric(ctx))) * rightCurve,
        };
    }

    internal override double NumericAt(SimulationContext ctx, SimTime time) =>
        IsArithmetic ? Arithmetic(left.NumericAt(ctx, time), right.NumericAt(ctx, time)) : EvaluateAt(ctx, time) ? 1.0 : 0.0;

    internal override bool EvaluateAt(SimulationContext ctx, SimTime time) => binaryOperator switch
    {
        BinaryOperator.And => left.EvaluateAt(ctx, time) && right.EvaluateAt(ctx, time),
        BinaryOperator.Or => left.EvaluateAt(ctx, time) || right.EvaluateAt(ctx, time),
        BinaryOperator.Less => left.NumericAt(ctx, time) < right.NumericAt(ctx, time),
        BinaryOperator.LessEqual => left.NumericAt(ctx, time) <= right.NumericAt(ctx, time),
        BinaryOperator.Greater => left.NumericAt(ctx, time) > right.NumericAt(ctx, time),
        BinaryOperator.GreaterEqual => left.NumericAt(ctx, time) >= right.NumericAt(ctx, time),
        BinaryOperator.Equal => Math.Abs(left.NumericAt(ctx, time) - right.NumericAt(ctx, time)) < Tolerance.AplEquality,
        BinaryOperator.NotEqual => Math.Abs(left.NumericAt(ctx, time) - right.NumericAt(ctx, time)) >= Tolerance.AplEquality,
        _ => NumericAt(ctx, time) != 0.0,
    };

    public override SimTime NextChange(SimulationContext ctx)
    {
        if (binaryOperator is BinaryOperator.And or BinaryOperator.Or) return Crossing.Earlier(left.NextChange(ctx), right.NextChange(ctx));
        if (!IsComparison) return base.NextChange(ctx);
        var until = Crossing.Earlier(left.Until(ctx), right.Until(ctx));
        if (left.IsLevel(ctx) && right.IsLevel(ctx)) return Crossing.Later(ctx.CurrentTime, until);
        var difference = left.Curve(ctx) - right.Curve(ctx);
        return binaryOperator is BinaryOperator.Equal or BinaryOperator.NotEqual
            ? Crossing.First(ctx, this, until, difference.NumeratorLess(-Tolerance.AplEquality), difference.NumeratorLess(Tolerance.AplEquality), difference.Denominator)
            : Crossing.First(ctx, this, until, difference.Numerator, difference.Denominator);
    }
}
