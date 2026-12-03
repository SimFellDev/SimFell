using FellowshipSim.Core.APL.Expressions;

namespace FellowshipSim.Core.APL;

public static class AplActionOptions
{
    public static IReadOnlyList<(string Syntax, AplDoc Doc)> All { get; } =
    [
        ($"{AplActionLine.ListPrefix}+=/<ability>", new("Action", $"Casts the ability. Each decision starts at the top of the {AplActionLine.DefaultList} list.")),
        ($"{AplActionLine.ListPrefix}.<list>+=/<ability>", new("Action in a list", "An action in the named list.")),
        ($"{AplActionLine.ConditionKey}=<expression>", new("Condition", "The action runs only if the expression is true (not 0).")),
        .. Enum.GetValues<AplTargetSelection>().Select(s =>
            ($"{AplActionLine.TargetIfKey}={AplTargetIf.Prefix(s)}:<expression>", new AplDoc(AplTargetIf.Label(s), AplTargetIf.Description(s)))),
        ($"{AplActionLine.TargetIfKey}=min:{PropertyExpression.MemberScope}.<value>", new("Party member target", AplTargetIf.MemberDescription)),
        ($"{AplActionLine.UseOffGcdKey}=1", new("Use off the global cooldown",
            "The action is also a candidate while the global cooldown runs. Without it, the action waits for the global cooldown to end.")),
        ($"{AplActionLine.UseWhileCastingKey}=1", new("Use while casting",
            "The action is also a candidate while a cast or a channel runs, for an ability off the global cooldown. Without it, the action waits for the cast or channel to end.")),
        ($"{AplActionLine.InterruptIfKey}=<expression>", new("Interrupt if",
            $"For a channeled ability: the channel this action started stops when the expression is true and an action above this one is ready to cast. The check runs right after each tick of the channel, once the global cooldown has ended. The expression reads {PropertyExpression.ChannelTicksProperty} (the ticks so far), {PropertyExpression.ChannelSecondsProperty} (seconds since the channel started) and {PropertyExpression.ChannelPercentProperty} (the part of the channel duration gone, in percent).")),
        ($"{AplActionLine.InterruptImmediateKey}=1", new("Interrupt immediately",
            $"With {AplActionLine.InterruptIfKey}: the channel stops the moment the expression is true, with no wait for a tick or the global cooldown.")),
        ($"{AplActionLine.TargetAllyKey}=1", new("Target an ally",
            $"For an ability that damages an enemy or heals an ally (Twilight Skybolt): the cast heals a party member. {AplActionLine.TargetIfKey}=min:{PropertyExpression.MemberScope}.<value> picks the member, and {PropertyExpression.MemberScope}.* in the condition reads it. Without {AplActionLine.TargetIfKey}, the cast heals the hero.")),
        ($"{AplSwitchTarget.ActionName},{AplActionLine.TargetIfKey}=<expression>", new(AplSwitchTarget.Label, AplSwitchTarget.Description)),
        .. Enum.GetValues<AplListAction>().Select(a =>
            ($"{a.Name()},{AplActionLine.ListNameKey}=<list>", new AplDoc(a == AplListAction.Run ? "Run action list" : "Call action list", a.Description()))),
        ($"{AplVariable.ActionName},{AplVariable.NameKey}=<name>", new("Set a variable", $"Changes the variable {PropertyExpression.VariableScope}.<name> and casts nothing. In the editor, the action type Set a variable has the name, op, value and default as fields.")),
        ($"{AplVariable.ValueKey}=<expression>", new("Variable value", "The value the variable action sets, adds or subtracts.")),
        .. Enum.GetValues<AplVariableOp>().Select(op =>
            ($"{AplVariable.OpKey}={op.ToString().ToLowerInvariant()}", new AplDoc($"Variable op: {op.ToString().ToLowerInvariant()}", AplVariable.Description(op)))),
        ($"{AplVariable.DefaultKey}=<number>", new("Variable default", "The value of the variable at the start of each fight. 0 if the action has no default.")),
    ];
}
