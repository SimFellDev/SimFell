using System.Text.Json.Serialization;
using FellowshipSim.Core.APL.Expressions;

namespace FellowshipSim.Core.APL;

public class AplAction
{
    public string AbilityName { get; init; } = string.Empty;
    public IAplExpression? Condition { get; init; }
    public AplTargetIf? TargetIf { get; init; }
    public string RawLine { get; init; } = string.Empty;
    public int LineNumber { get; internal set; }
    public AplListAction? ListAction { get; init; }
    public string? ListName { get; init; }
    public AplVariable? Variable { get; init; }
    public bool SwitchTarget { get; init; }

    public bool UseOffGcd { get; init; }

    public bool UseWhileCasting { get; init; }

    public IAplExpression? InterruptIf { get; init; }

    public bool InterruptImmediate { get; init; }

    public bool TargetAlly { get; init; }

    public bool ConditionHolds(Hero hero, SimulationContext ctx) => Condition == null || Condition.Evaluate(hero, ctx);

    public bool CanExecute(Hero hero, SimulationContext ctx)
    {
        if (ResolveAbility(hero) is { } memberAbility && TargetsMemberFor(memberAbility))
        {
            if (!TrySelectMember(hero, ctx, memberAbility, out var member)) return false;
            if (Condition != null && !AtMember(ctx, member, () => Condition.Evaluate(hero, ctx))) return false;
            return memberAbility.CanCast(ctx);
        }

        if (!TrySelectTarget(hero, ctx, out var target))
        {
            return false;
        }

        if (Condition != null && !AtTarget(ctx, target, () => Condition.Evaluate(hero, ctx)))
        {
            return false;
        }

        var ability = ResolveAbility(hero);
        return ability == null || ability.CanCast(ctx);
    }

    public Ability? ResolveAbility(Hero hero) => AplNames.FindAbility(hero, AbilityName);

    public bool Execute(Hero hero, SimulationContext ctx)
    {
        if (ResolveAbility(hero) is { } memberAbility && TargetsMemberFor(memberAbility))
        {
            return TrySelectMember(hero, ctx, memberAbility, out var member)
                && ctx.BeginCast(hero, memberAbility, ctx.Player.CurrentTarget ?? ctx.ActiveEnemies.FirstOrDefault(), member: member).Succeeded;
        }

        if (!TrySelectTarget(hero, ctx, out var target))
        {
            return false;
        }
        if (target == null)
        {
            target = ctx.AddEnemy(1, 1, "Target Dummy");
            ctx.Player.CurrentTarget = target;
        }

        var ability = ResolveAbility(hero);
        return ability != null && ctx.BeginCast(hero, ability, target).Succeeded;
    }

    private bool TrySelectTarget(Hero hero, SimulationContext ctx, out EnemyTarget? target)
    {
        target = ctx.Player.CurrentTarget ?? ctx.ActiveEnemies.FirstOrDefault();
        if (TargetIf == null || ctx.ActiveEnemies.Count == 0) return true;
        target = TargetIf.Select(hero, ctx, ctx.ActiveEnemies);
        return target != null;
    }

    internal static bool TargetsMember(Ability ability) =>
        ability.TargetKind is AbilityTargetKind.LivingMember or AbilityTargetKind.DeadMember;

    internal static bool TargetsAlly(Ability ability) => ability.HealsAnAlly && !TargetsMember(ability);

    internal bool TargetsMemberFor(Ability ability) => TargetsMember(ability) || TargetAlly && TargetsAlly(ability);

    private bool TrySelectMember(Hero hero, SimulationContext ctx, Ability ability, out PartyMember? member)
    {
        var dead = ability.TargetKind == AbilityTargetKind.DeadMember;
        if (TargetIf == null && !dead)
        {
            member = ctx.HeroMember.Health.IsDead ? null : ctx.HeroMember;
            return member != null;
        }
        var candidates = ctx.Party.Where(m => m.Health.IsDead == dead).ToList();
        member = TargetIf == null ? candidates.FirstOrDefault() : TargetIf.SelectMember(hero, ctx, candidates);
        return member != null;
    }

    internal static T AtMember<T>(SimulationContext ctx, PartyMember? member, Func<T> read)
    {
        var current = ctx.AplMember;
        ctx.AplMember = member;
        try
        {
            return read();
        }
        finally
        {
            ctx.AplMember = current;
        }
    }

    internal static T AtTarget<T>(SimulationContext ctx, EnemyTarget? target, Func<T> read)
    {
        var current = ctx.Player.CurrentTarget;
        if (target == null || target == current) return read();
        ctx.Player.CurrentTarget = target;
        try
        {
            return read();
        }
        finally
        {
            ctx.Player.CurrentTarget = current;
        }
    }

    public override string ToString() => Variable != null ? $"{AplVariable.ActionName},{Variable}" + (Condition != null ? $",if={Condition}" : "") :
        AbilityName + (ListName != null ? $",{AplActionLine.ListNameKey}={ListName}" : "") + (UseOffGcd ? $",{AplActionLine.UseOffGcdKey}=1" : "") + (UseWhileCasting ? $",{AplActionLine.UseWhileCastingKey}=1" : "")
        + (InterruptIf != null ? $",{AplActionLine.InterruptIfKey}={InterruptIf}" : "") + (InterruptImmediate ? $",{AplActionLine.InterruptImmediateKey}=1" : "") + (TargetAlly ? $",{AplActionLine.TargetAllyKey}=1" : "")
        + (TargetIf != null ? $",target_if={TargetIf}" : "") + (Condition != null ? $",if={Condition}" : "");
}

[JsonConverter(typeof(JsonStringEnumConverter<AplVariableOp>))]
public enum AplVariableOp
{
    Set,
    Add,
    Sub,
    Reset,
}

public sealed record AplVariable(string Name, AplVariableOp Operation, IAplExpression? Value, double Default)
{
    public const string ActionName = "variable";
    public const string NameKey = "name";
    public const string ValueKey = "value";
    public const string OpKey = "op";
    public const string DefaultKey = "default";

    public static string Description(AplVariableOp variableOperation) => variableOperation switch
    {
        AplVariableOp.Set => "The variable becomes the value. A variable action with no op uses set.",
        AplVariableOp.Add => "Adds the value to the variable.",
        AplVariableOp.Sub => "Subtracts the value from the variable.",
        AplVariableOp.Reset => "Sets the variable back to its default. This op needs no value.",
        _ => throw new ArgumentOutOfRangeException(nameof(variableOperation), variableOperation, null)
    };

    public override string ToString() =>
        $"{NameKey}={Name}" + (Value != null ? $",{ValueKey}={Value}" : "") + $",{OpKey}={Operation.ToString().ToLowerInvariant()}";
}
