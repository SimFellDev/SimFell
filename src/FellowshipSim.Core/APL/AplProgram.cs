using FellowshipSim.Core.APL.Debugging;
using FellowshipSim.Core.APL.Expressions;

namespace FellowshipSim.Core.APL;

public sealed class AplProgram
{
    private readonly record struct SourceLine(string List, AplAction Action);

    private readonly Hero _hero;
    private readonly BoundAplList? _default;
    private readonly BoundAplList[] _lists;
    private readonly BoundAplAction[] _swings;
    private readonly bool _swingsReadTheCooldownAlone;

    private AplProgram(Hero hero, BoundAplList? defaultList, BoundAplList[] lists)
    {
        (_hero, _default, _lists) = (hero, defaultList, lists);
        foreach (var action in lists.SelectMany(list => list.Steps).OfType<BoundAplAction>())
        {
            HasOffGcdActions |= action.UseOffGcd;
            HasWhileCastingActions |= action.UseWhileCasting && action.Ability.IgnoresGcd;
        }
        _swings = lists.SelectMany(list => list.Steps).OfType<BoundAplAction>().Where(action => action.Ability.IsAutoAttack).ToArray();
        _swingsReadTheCooldownAlone = !HasOffGcdActions
            && _swings.All(action => action is { Condition: null, TargetSelection: null } && defaultList?.Steps.Contains(action) == true);
    }

    public bool HasOffGcdActions { get; }

    public bool HasAutoAttacks => _swings.Length > 0;

    public bool HasWhileCastingActions { get; }

    public AplDecisionHold HoldOf(SimulationContext ctx)
    {
        if (_hero.CurrentCast != null || _hero.CurrentChannel != null) return AplDecisionHold.Cast;
        var left = (_hero.GlobalCooldownEndTime - ctx.CurrentTime).TotalSeconds;
        return left > ctx.GlobalCooldownToleranceSeconds || ctx.CurrentTime < ctx.ReactionEndTime ? AplDecisionHold.GlobalCooldown : AplDecisionHold.None;
    }

    public IReadOnlyList<BoundAplStep> Actions => _default?.Steps ?? [];

    public static AplProgram Bind(AplActionLists lists, Hero hero)
    {
        var bound = lists.Lists.Values.ToDictionary(actions => actions, _ => new BoundAplList());
        var variables = new BoundVariables();
        foreach (var actions in lists.Lists.Values)
        {
            bound[actions].Steps = actions.Select(action => BindStep(action, hero, lists, bound, variables)).OfType<BoundAplStep>().ToArray();
        }
        return new AplProgram(hero, DefaultOf(lists, bound), bound.Values.ToArray());
    }

    private static BoundAplList? DefaultOf(AplActionLists lists, Dictionary<List<AplAction>, BoundAplList> bound) =>
        lists.Default is { } actions ? bound[actions] : null;

    internal static AplProgram BindTraced(AplActionLists lists, Hero hero)
    {
        var sourceLines = lists.Lists.SelectMany(kv => kv.Value.Select(action => new SourceLine(kv.Key, action)))
            .OrderBy(line => line.Action.LineNumber).ToList();
        var lineOf = Enumerable.Range(0, sourceLines.Count).ToDictionary(index => sourceLines[index].Action);
        var bound = lists.Lists.Values.ToDictionary(actions => actions, _ => new BoundAplList());
        var variables = new BoundVariables();
        var inBuild = new HashSet<AplAction>();
        foreach (var actions in lists.Lists.Values)
        {
            var steps = new List<BoundAplStep>();
            foreach (var action in actions)
            {
                if (BindStep(action, hero, lists, bound, variables) is not { } step) continue;
                inBuild.Add(action);
                step.Line = lineOf[action];
                if (action.Condition != null) step.ConditionProbe = AplProbe.Of(action.Condition, hero, variables);
                if (step is BoundAplAction or BoundAplSwitchTarget && action.TargetIf != null)
                {
                    step.TargetIfProbe = AplProbe.Of(action.TargetIf.Expression, hero, variables);
                }
                steps.Add(step);
            }
            bound[actions].Steps = steps.ToArray();
        }
        var lines = sourceLines.Select(line => new AplTraceLine(line.List, line.Action.LineNumber, line.Action.RawLine, inBuild.Contains(line.Action))).ToList();
        return new AplProgram(hero, DefaultOf(lists, bound), bound.Values.ToArray())
        {
            Log = new AplDecisionLog(hero, lines, variables),
        };
    }

    internal AplDecisionLog? Log { get; private init; }

    public SimTime NextDecision(SimulationContext ctx) =>
        Crossing.Earlier(ctx.Kernel.PeekNextTime() ?? SimTime.Infinite, NextChange(ctx));

    public SimTime NextDecision(SimulationContext ctx, AplDecisionHold hold)
    {
        if (hold != AplDecisionHold.GlobalCooldown || !_swingsReadTheCooldownAlone) return NextDecision(ctx);
        var next = SimTime.Infinite;
        foreach (var action in _swings) next = Crossing.Earlier(next, action.Ability.NextCastChange(ctx));
        return Crossing.Later(ctx.CurrentTime, next);
    }

    public SimTime NextChange(SimulationContext ctx)
    {
        var now = ctx.CurrentTime;
        var next = SimTime.Infinite;
        foreach (var list in _lists)
        {
            foreach (var step in list.Steps)
            {
                var change = step switch
                {
                    BoundAplAction action => action.NextChange(ctx),
                    BoundAplSwitchTarget switchTarget => switchTarget.NextChange(ctx),
                    BoundAplVariable variable => Crossing.Earlier(variable.Condition?.NextChange(ctx) ?? SimTime.Infinite,
                        variable.Value?.NextChange(ctx) ?? SimTime.Infinite),
                    _ => step.Condition?.NextChange(ctx) ?? SimTime.Infinite,
                };
                next = Crossing.Earlier(next, change);
            }
        }
        return Crossing.Later(now, next);
    }

    private static BoundAplStep? BindStep(AplAction action, Hero hero, AplActionLists lists, Dictionary<List<AplAction>, BoundAplList> bound,
        BoundVariables variables)
    {
        var condition = action.Condition == null ? null : BoundExpression.Bind(action.Condition, hero, variables);
        if (action.Variable is { } variable)
        {
            var slot = variables.Slot(variable.Name);
            slot.Default = variable.Default;
            var value = variable.Value == null ? null : BoundExpression.Bind(variable.Value, hero, variables);
            return new BoundAplVariable(slot, variable.Operation, value, condition);
        }
        if (action.ListAction is { } listAction)
        {
            if (lists.Named(action.ListName!) is not { } actions)
            {
                throw new InvalidOperationException($"APL: no action list named `{action.ListName}`.");
            }
            return new BoundAplListAction(bound[actions], listAction, condition);
        }
        if (action.SwitchTarget)
        {
            var pick = action.TargetIf ?? throw new InvalidOperationException($"APL: `{AplSwitchTarget.ActionName}` needs `{AplActionLine.TargetIfKey}=<expression>`.");
            return new BoundAplSwitchTarget(new BoundTargetIf(pick.Selection, BoundExpression.Bind(pick.Expression, hero, variables)), condition);
        }
        if (action.ResolveAbility(hero) is not { } ability)
        {
            if (AnyBuildHas(hero, action.AbilityName)) return null;
            throw new InvalidOperationException($"APL: {hero.GetType().Name} has no ability named `{action.AbilityName}`.");
        }
        var targetIf = action.TargetIf == null ? null : new BoundTargetIf(action.TargetIf.Selection, BoundExpression.Bind(action.TargetIf.Expression, hero, variables));
        var interruptIf = action.InterruptIf == null ? null : BoundExpression.Bind(action.InterruptIf, hero, variables);
        return new BoundAplAction(hero, ability, condition, targetIf, action.UseOffGcd, action.UseWhileCasting, action.TargetsMemberFor(ability))
        {
            InterruptIf = interruptIf,
            InterruptImmediate = action.InterruptImmediate,
        };
    }

    private static readonly System.Collections.Concurrent.ConcurrentDictionary<Type, IReadOnlyList<AplName>> BuildAbilities = new();

    private static bool AnyBuildHas(Hero hero, string aplName)
    {
        if (!Catalog.HasHero(hero.GetType().Name)) return false;
        var abilities = BuildAbilities.GetOrAdd(hero.GetType(), type => AplVocabulary.For(type.Name).Abilities);
        var key = AplNames.Slug(aplName).Replace("_", "");
        return abilities.Any(a => a.Slug.Replace("_", "") == key);
    }

    private BoundAplAction? _channelAction;

    private ActiveChannel? _seenChannel;
    private int _ticksSeen;

    private BoundAplAction? InterruptibleAction =>
        _hero.CurrentChannel is { } channel && _channelAction is { InterruptIf: not null } action && channel.Ability == action.Ability ? action : null;

    public bool TryInterrupt(SimulationContext ctx)
    {
        if (InterruptibleAction is not { } action) return false;
        var channel = _hero.CurrentChannel!;
        if (!action.InterruptImmediate)
        {
            if (channel != _seenChannel) (_seenChannel, _ticksSeen) = (channel, 0);
            var ticked = channel.Ticks.TicksFired > _ticksSeen;
            _ticksSeen = channel.Ticks.TicksFired;
            if (!ticked) return false;
            var left = (_hero.GlobalCooldownEndTime - ctx.CurrentTime).TotalSeconds;
            if (left > ctx.GlobalCooldownToleranceSeconds) return false;
        }
        if (!action.InterruptHolds(ctx, channel.Target)) return false;
        if (ReadyAbove(ctx, _default, action) != Scan.Ready) return false;
        return ctx.InterruptChannel(_hero);
    }

    private enum Scan
    {
        None,
        Ready,
        Channel,
    }

    private static Scan ReadyAbove(SimulationContext ctx, BoundAplList? list, BoundAplAction channel)
    {
        if (list == null || list.Running) return Scan.None;
        list.Running = true;
        try
        {
            foreach (var step in list.Steps)
            {
                switch (step)
                {
                    case BoundAplAction action when action == channel:
                        return Scan.Channel;
                    case BoundAplAction action:
                        if (action.CanExecute(ctx)) return Scan.Ready;
                        break;
                    case BoundAplListAction listAction when !listAction.List.Running && listAction.ConditionHolds(ctx):
                        var found = ReadyAbove(ctx, listAction.List, channel);
                        if (found != Scan.None || listAction.Kind == AplListAction.Run) return found;
                        break;
                }
            }
            return Scan.None;
        }
        finally
        {
            list.Running = false;
        }
    }

    public SimTime NextInterruptCheck(SimulationContext ctx)
    {
        if (InterruptibleAction is not { } action) return SimTime.Infinite;
        var next = ctx.Kernel.PeekNextTime() ?? SimTime.Infinite;
        if (!action.InterruptImmediate) return next;
        return Crossing.Earlier(next, Crossing.Later(ctx.CurrentTime, action.InterruptChange(ctx, _hero.CurrentChannel!.Target)));
    }

    public bool TryAct(SimulationContext ctx)
    {
        var hold = HoldOf(ctx);
        if (Log is not { } log) return TryAct(ctx, _default, hold, default(NoDecisionTrace));
        log.Begin(ctx);
        var acted = TryAct(ctx, _default, hold, new LoggedDecisionTrace(log));
        log.End();
        return acted;
    }

    private bool TryAct<TTrace>(SimulationContext ctx, BoundAplList? list, AplDecisionHold hold, TTrace trace) where TTrace : struct, IAplDecisionTrace
    {
        if (list == null || list.Running) return false;
        list.Running = true;
        try
        {
            foreach (var step in list.Steps)
            {
                if (step is BoundAplVariable variable)
                {
                    var holds = variable.ConditionHolds(ctx);
                    trace.Variable(variable, ctx, holds);
                    if (holds)
                    {
                        variable.Run(ctx);
                        trace.VariableSet(variable, ctx);
                    }
                    continue;
                }
                if (step is BoundAplListAction listAction)
                {
                    var running = listAction.List.Running;
                    var enters = !running && listAction.ConditionHolds(ctx);
                    trace.ListAction(listAction, ctx,
                        running ? AplStepOutcome.ListRunning : enters ? AplStepOutcome.ListEntered : AplStepOutcome.ConditionFalse);
                    if (!enters) continue;
                    var acted = TryAct(ctx, listAction.List, hold, trace);
                    trace.ListEnded();
                    if (acted || listAction.Kind == AplListAction.Run) return acted;
                    continue;
                }
                if (step is BoundAplSwitchTarget switchTarget)
                {
                    if (hold == AplDecisionHold.Cast) continue;
                    trace.SwitchTarget(switchTarget, ctx);
                    switchTarget.Run(ctx);
                    continue;
                }
                var action = (BoundAplAction)step;
                if (!action.IsCandidate(hold)) continue;
                var canExecute = action.CanExecute(ctx);
                trace.Action(action, ctx, canExecute);
                if (!canExecute) continue;
                var attempt = action.Execute(ctx);
                trace.Cast(attempt);
                if (attempt.Succeeded)
                {
                    if (action.Ability.IsChanneled) _channelAction = action;
                    return true;
                }
            }
            return false;
        }
        finally
        {
            list.Running = false;
        }
    }

}

internal sealed class BoundAplList
{
    public BoundAplStep[] Steps { get; set; } = [];
    public bool Running { get; set; }
}

public abstract class BoundAplStep
{
    private protected BoundAplStep(BoundExpression? condition) => Condition = condition;

    public BoundExpression? Condition { get; }

    internal int Line { get; set; } = -1;

    internal AplProbe? ConditionProbe { get; set; }

    internal AplProbe? TargetIfProbe { get; set; }

    public bool ConditionHolds(SimulationContext ctx) => Condition == null || Condition.Evaluate(ctx);
}

public sealed class BoundAplListAction : BoundAplStep
{
    internal BoundAplListAction(BoundAplList list, AplListAction kind, BoundExpression? condition) : base(condition)
    {
        List = list;
        Kind = kind;
    }

    internal BoundAplList List { get; }
    public AplListAction Kind { get; }
}

public sealed class BoundAplVariable : BoundAplStep
{
    private readonly BoundVariableSlot _slot;
    private readonly AplVariableOp _variableOperation;

    internal BoundAplVariable(BoundVariableSlot slot, AplVariableOp variableOperation, BoundExpression? value, BoundExpression? condition) : base(condition)
    {
        _slot = slot;
        _variableOperation = variableOperation;
        Value = value;
    }

    public BoundExpression? Value { get; }

    internal double Read(SimulationContext ctx) => _slot.Read(ctx);

    public void Run(SimulationContext ctx)
    {
        var value = Value?.EvaluateNumeric(ctx) ?? 0.0;
        _slot.Write(ctx, _variableOperation switch
        {
            AplVariableOp.Add => _slot.Read(ctx) + value,
            AplVariableOp.Sub => _slot.Read(ctx) - value,
            AplVariableOp.Reset => _slot.Default,
            _ => value,
        });
    }
}

internal sealed record BoundTargetIf(AplTargetSelection Selection, BoundExpression Expression)
{
    public SimTime NextChange(SimulationContext ctx, IReadOnlyList<EnemyTarget> candidates)
    {
        var (selection, expression) = this;
        var now = ctx.CurrentTime;
        var next = SimTime.Infinite;
        if (selection == AplTargetSelection.First)
        {
            foreach (var enemy in candidates) next = Crossing.Earlier(next, ChangeAt(ctx, enemy, expression));
            return next;
        }
        var current = ctx.Player.CurrentTarget;
        var level = true;
        try
        {
            for (var i = 0; i < candidates.Count; i++)
            {
                ctx.Player.CurrentTarget = candidates[i];
                level &= expression.IsLevel(ctx);
                next = Crossing.Earlier(next, Crossing.Later(now, expression.Until(ctx)));
            }
        }
        finally
        {
            ctx.Player.CurrentTarget = current;
        }
        if (level) return next;
        var curves = new TimeCurve[candidates.Count];
        try
        {
            for (var i = 0; i < candidates.Count; i++)
            {
                ctx.Player.CurrentTarget = candidates[i];
                curves[i] = expression.Curve(ctx);
            }
        }
        finally
        {
            ctx.Player.CurrentTarget = current;
        }
        var roots = new List<double>();
        for (var i = 0; i < curves.Length; i++)
        {
            for (var j = i + 1; j < curves.Length; j++)
            {
                var difference = curves[i] - curves[j];
                Polynomial.Roots(difference.Numerator, Crossing.SearchStartMilliseconds, next.Milliseconds - (double)now.Milliseconds, roots);
                Polynomial.Roots(difference.Denominator, Crossing.SearchStartMilliseconds, next.Milliseconds - (double)now.Milliseconds, roots);
            }
        }
        roots.Sort();
        var picked = PickAt(ctx, candidates, now);
        foreach (var root in roots)
        {
            if (Crossing.FirstAround(now, next, root, time => PickAt(ctx, candidates, time) != picked) is { } changed) return changed;
        }
        return next;
    }

    private EnemyTarget? PickAt(SimulationContext ctx, IReadOnlyList<EnemyTarget> candidates, SimTime time)
    {
        var (selection, expression) = this;
        EnemyTarget? best = null;
        var bestValue = 0.0;
        var current = ctx.Player.CurrentTarget;
        try
        {
            foreach (var enemy in candidates)
            {
                ctx.Player.CurrentTarget = enemy;
                var value = expression.NumericAt(ctx, time);
                if (best == null || (selection == AplTargetSelection.Min ? value < bestValue : value > bestValue))
                {
                    best = enemy;
                    bestValue = value;
                }
            }
        }
        finally
        {
            ctx.Player.CurrentTarget = current;
        }
        return best;
    }

    public EnemyTarget? Select(SimulationContext ctx, IReadOnlyList<EnemyTarget> candidates)
    {
        var (selection, expression) = this;
        EnemyTarget? best = null;
        var bestValue = 0.0;
        for (var i = 0; i < candidates.Count; i++)
        {
            var enemy = candidates[i];
            if (selection == AplTargetSelection.First)
            {
                if (EvaluateAt(ctx, enemy, expression)) return enemy;
                continue;
            }
            var value = EvaluateNumericAt(ctx, enemy, expression);
            if (best == null || (selection == AplTargetSelection.Min ? value < bestValue : value > bestValue))
            {
                best = enemy;
                bestValue = value;
            }
        }
        return best;
    }

    public static SimTime ChangeAt(SimulationContext ctx, EnemyTarget? target, BoundExpression expression)
    {
        var current = ctx.Player.CurrentTarget;
        if (target == null || target == current) return expression.NextChange(ctx);
        ctx.Player.CurrentTarget = target;
        try
        {
            return expression.NextChange(ctx);
        }
        finally
        {
            ctx.Player.CurrentTarget = current;
        }
    }

    public static bool EvaluateAt(SimulationContext ctx, EnemyTarget? target, BoundExpression expression)
    {
        var current = ctx.Player.CurrentTarget;
        if (target == null || target == current) return expression.Evaluate(ctx);
        ctx.Player.CurrentTarget = target;
        try
        {
            return expression.Evaluate(ctx);
        }
        finally
        {
            ctx.Player.CurrentTarget = current;
        }
    }

    private static double EvaluateNumericAt(SimulationContext ctx, EnemyTarget? target, BoundExpression expression)
    {
        var current = ctx.Player.CurrentTarget;
        if (target == null || target == current) return expression.EvaluateNumeric(ctx);
        ctx.Player.CurrentTarget = target;
        try
        {
            return expression.EvaluateNumeric(ctx);
        }
        finally
        {
            ctx.Player.CurrentTarget = current;
        }
    }

    public PartyMember? SelectMember(SimulationContext ctx, List<PartyMember> candidates)
    {
        var (selection, expression) = this;
        PartyMember? best = null;
        var bestValue = 0.0;
        var current = ctx.AplMember;
        try
        {
            for (var i = 0; i < candidates.Count; i++)
            {
                var member = candidates[i];
                ctx.AplMember = member;
                if (selection == AplTargetSelection.First)
                {
                    if (expression.Evaluate(ctx)) return member;
                    continue;
                }
                var value = expression.EvaluateNumeric(ctx);
                if (best == null || (selection == AplTargetSelection.Min ? value < bestValue : value > bestValue))
                {
                    best = member;
                    bestValue = value;
                }
            }
        }
        finally
        {
            ctx.AplMember = current;
        }
        return best;
    }

    public SimTime MemberNextChange(SimulationContext ctx, List<PartyMember> candidates)
    {
        var (selection, expression) = this;
        var now = ctx.CurrentTime;
        var next = SimTime.Infinite;
        var current = ctx.AplMember;
        var level = true;
        try
        {
            for (var i = 0; i < candidates.Count; i++)
            {
                ctx.AplMember = candidates[i];
                if (selection == AplTargetSelection.First)
                {
                    next = Crossing.Earlier(next, expression.NextChange(ctx));
                    continue;
                }
                level &= expression.IsLevel(ctx);
                next = Crossing.Earlier(next, Crossing.Later(now, expression.Until(ctx)));
            }
        }
        finally
        {
            ctx.AplMember = current;
        }
        if (selection == AplTargetSelection.First || level) return next;
        return MemberCrossing(ctx, candidates, next);
    }

    private SimTime MemberCrossing(SimulationContext ctx, List<PartyMember> candidates, SimTime next)
    {
        var expression = Expression;
        var now = ctx.CurrentTime;
        var current = ctx.AplMember;
        var curves = new TimeCurve[candidates.Count];
        try
        {
            for (var i = 0; i < candidates.Count; i++)
            {
                ctx.AplMember = candidates[i];
                curves[i] = expression.Curve(ctx);
            }
        }
        finally
        {
            ctx.AplMember = current;
        }
        var roots = new List<double>();
        for (var i = 0; i < curves.Length; i++)
        {
            for (var j = i + 1; j < curves.Length; j++)
            {
                var difference = curves[i] - curves[j];
                Polynomial.Roots(difference.Numerator, Crossing.SearchStartMilliseconds, next.Milliseconds - (double)now.Milliseconds, roots);
                Polynomial.Roots(difference.Denominator, Crossing.SearchStartMilliseconds, next.Milliseconds - (double)now.Milliseconds, roots);
            }
        }
        roots.Sort();
        var picked = MemberPickAt(ctx, candidates, now);
        foreach (var root in roots)
        {
            if (Crossing.FirstAround(now, next, root, time => MemberPickAt(ctx, candidates, time) != picked) is { } changed) return changed;
        }
        return next;
    }

    private PartyMember? MemberPickAt(SimulationContext ctx, List<PartyMember> candidates, SimTime time)
    {
        var (selection, expression) = this;
        PartyMember? best = null;
        var bestValue = 0.0;
        var current = ctx.AplMember;
        try
        {
            foreach (var member in candidates)
            {
                ctx.AplMember = member;
                var value = expression.NumericAt(ctx, time);
                if (best == null || (selection == AplTargetSelection.Min ? value < bestValue : value > bestValue))
                {
                    best = member;
                    bestValue = value;
                }
            }
        }
        finally
        {
            ctx.AplMember = current;
        }
        return best;
    }

    public static T AtMember<T>(SimulationContext ctx, PartyMember? member, BoundExpression expression, Func<BoundExpression, SimulationContext, T> read)
    {
        var current = ctx.AplMember;
        ctx.AplMember = member;
        try
        {
            return read(expression, ctx);
        }
        finally
        {
            ctx.AplMember = current;
        }
    }
}

public sealed class BoundAplAction : BoundAplStep
{
    private readonly Hero _hero;
    private readonly BoundTargetIf? _targetIf;

    internal BoundAplAction(Hero hero, Ability ability, BoundExpression? condition, BoundTargetIf? targetIf, bool useOffGcd = false,
        bool useWhileCasting = false, bool targetsMember = false) : base(condition)
    {
        _hero = hero;
        Ability = ability;
        _targetIf = targetIf;
        UseOffGcd = useOffGcd;
        UseWhileCasting = useWhileCasting;
        if (targetsMember || AplAction.TargetsMember(ability))
        {
            _candidates = [];
            _deadMembers = ability.TargetKind == AbilityTargetKind.DeadMember;
        }
    }

    private readonly List<PartyMember>? _candidates;
    private readonly bool _deadMembers;

    internal bool TargetsMember => _candidates != null;

    public Ability Ability { get; }

    public bool UseOffGcd { get; }

    public bool UseWhileCasting { get; }

    public BoundExpression? InterruptIf { get; init; }

    public bool InterruptImmediate { get; init; }

    internal bool InterruptHolds(SimulationContext ctx, EnemyTarget? target) =>
        InterruptIf != null && BoundTargetIf.EvaluateAt(ctx, target, InterruptIf);

    internal SimTime InterruptChange(SimulationContext ctx, EnemyTarget? target) =>
        InterruptIf == null ? SimTime.Infinite : BoundTargetIf.ChangeAt(ctx, target, InterruptIf);

    public bool IsCandidate(AplDecisionHold hold) => hold switch
    {
        AplDecisionHold.GlobalCooldown => UseOffGcd || Ability.IsAutoAttack,
        AplDecisionHold.Cast => UseWhileCasting && Ability.IgnoresGcd,
        _ => true,
    };

    internal AplTargetSelection? TargetSelection => _targetIf?.Selection;

    public bool CanExecute(SimulationContext ctx)
    {
        if (_candidates != null) return CanExecuteOnMember(ctx);
        if (!TrySelectTarget(ctx, out var target)) return false;
        if (Condition != null && !BoundTargetIf.EvaluateAt(ctx, target, Condition)) return false;
        return Ability.CanCast(ctx);
    }

    private bool CanExecuteOnMember(SimulationContext ctx)
    {
        if (!TrySelectMember(ctx, out var member)) return false;
        if (Condition != null && !BoundTargetIf.AtMember(ctx, member, Condition, static (e, c) => e.Evaluate(c))) return false;
        return Ability.CanCast(ctx);
    }

    internal bool TrySelectMember(SimulationContext ctx, out PartyMember? member)
    {
        if (_targetIf == null && !_deadMembers)
        {
            member = ctx.HeroMember.Health.IsDead ? null : ctx.HeroMember;
            return member != null;
        }
        var candidates = MemberCandidates(ctx);
        member = _targetIf == null ? (candidates.Count > 0 ? candidates[0] : null) : _targetIf.SelectMember(ctx, candidates);
        return member != null;
    }

    internal List<PartyMember> MemberCandidates(SimulationContext ctx)
    {
        var candidates = _candidates!;
        candidates.Clear();
        var party = ctx.Party;
        for (var i = 0; i < party.Count; i++)
        {
            if (party[i].Health.IsDead == _deadMembers) candidates.Add(party[i]);
        }
        return candidates;
    }

    public CastAttempt Execute(SimulationContext ctx)
    {
        if (_candidates != null)
        {
            if (!TrySelectMember(ctx, out var member)) return CastAttempt.Rejected(CastRefusalKind.NoPartyMember, "no party member");
            var enemies = ctx.ActiveEnemies;
            return ctx.BeginCast(_hero, Ability, ctx.Player.CurrentTarget ?? (enemies.Count > 0 ? enemies[0] : null), member: member);
        }
        if (!TrySelectTarget(ctx, out var target)) return CastAttempt.Rejected(CastRefusalKind.NoTarget, "no target");
        if (target == null)
        {
            target = ctx.AddEnemy(1, 1, "Target Dummy");
            ctx.Player.CurrentTarget = target;
        }

        return ctx.BeginCast(_hero, Ability, target);
    }

    internal SimTime NextChange(SimulationContext ctx)
    {
        var next = Ability.NextCastChange(ctx);
        if (_candidates != null) return Crossing.Earlier(next, MemberNextChange(ctx));
        var active = ctx.ActiveEnemies;
        if (_targetIf != null && active.Count > 0) next = Crossing.Earlier(next, _targetIf.NextChange(ctx, active));
        if (Condition != null)
        {
            TrySelectTarget(ctx, out var target);
            next = Crossing.Earlier(next, BoundTargetIf.ChangeAt(ctx, target, Condition));
        }
        return next;
    }

    private SimTime MemberNextChange(SimulationContext ctx)
    {
        var next = SimTime.Infinite;
        if (_targetIf != null)
        {
            var candidates = MemberCandidates(ctx);
            if (candidates.Count > 0) next = _targetIf.MemberNextChange(ctx, candidates);
        }
        if (Condition != null)
        {
            TrySelectMember(ctx, out var member);
            next = Crossing.Earlier(next, BoundTargetIf.AtMember(ctx, member, Condition, static (e, c) => e.NextChange(c)));
        }
        return next;
    }

    internal bool TrySelectTarget(SimulationContext ctx, out EnemyTarget? target)
    {
        var active = ctx.ActiveEnemies;
        target = ctx.Player.CurrentTarget ?? (active.Count > 0 ? active[0] : null);
        if (_targetIf == null || ctx.ActiveEnemies.Count == 0) return true;
        target = _targetIf.Select(ctx, ctx.ActiveEnemies);
        return target != null;
    }

    public override string ToString() => Ability.Name;
}
