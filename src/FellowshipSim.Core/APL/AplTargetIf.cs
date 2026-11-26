using System.Text.Json.Serialization;
using FellowshipSim.Core.APL.Expressions;

namespace FellowshipSim.Core.APL;

/// <summary>Target selection of <c>target_if</c>, written before a ':' (<c>target_if=min:expr</c>).</summary>
[JsonConverter(typeof(JsonStringEnumConverter<AplTargetSelection>))]
public enum AplTargetSelection
{
    /// <summary>The first active enemy for which the expression is true; the action is skipped when there is none. Written without a prefix or as "first:".</summary>
    First,
    /// <summary>The active enemy with the lowest value of the expression (the first of them on a tie).</summary>
    Min,
    /// <summary>The active enemy with the highest value of the expression (the first of them on a tie).</summary>
    Max,
}

/// <summary>
/// An action's <c>target_if</c>: target selection of its cast. <c>target.*</c> and <c>debuff.*</c> in <see cref="Expression"/>,
/// and in the action's <c>if</c>, read the enemy being considered.
/// </summary>
public sealed record AplTargetIf(AplTargetSelection Selection, IAplExpression Expression)
{
    /// <summary>The prefix before ':' in action lists ("first", "min", "max").</summary>
    public static string Prefix(AplTargetSelection selection) => selection.ToString().ToLowerInvariant();

    /// <summary>The selection as the visual editor names it.</summary>
    public static string Label(AplTargetSelection selection) => selection switch
    {
        AplTargetSelection.First => "First enemy where",
        AplTargetSelection.Min => "Enemy with the lowest",
        AplTargetSelection.Max => "Enemy with the highest",
        _ => throw new ArgumentOutOfRangeException(nameof(selection), selection, null)
    };

    /// <summary>The selection's meaning in the condition reference.</summary>
    public static string Description(AplTargetSelection selection) => selection switch
    {
        AplTargetSelection.First => "Casts the ability at the first enemy in combat for which the expression is true. If no enemy matches, the action does not run. first: is optional.",
        AplTargetSelection.Min => "Casts the ability at the enemy in combat with the lowest value of the expression. If enemies have the same value, the action uses the first of them.",
        AplTargetSelection.Max => "Casts the ability at the enemy in combat with the highest value of the expression. If enemies have the same value, the action uses the first of them.",
        _ => throw new ArgumentOutOfRangeException(nameof(selection), selection, null)
    } + " In the expression, target.* and debuff.* refer to each enemy in turn. In the if of the action, they refer to the selected enemy.";

    /// <summary>
    /// Target among <paramref name="candidates"/>, or null when <see cref="AplTargetSelection.First"/> finds
    /// none. Each candidate is the hero's current target while the expression reads it.
    /// </summary>
    public EnemyTarget? Select(Hero hero, SimulationContext ctx, IReadOnlyList<EnemyTarget> candidates)
    {
        EnemyTarget? best = null;
        double bestValue = 0;
        foreach (var enemy in candidates)
        {
            if (Selection == AplTargetSelection.First)
            {
                if (AplAction.AtTarget(ctx, enemy, () => Expression.Evaluate(hero, ctx))) return enemy;
                continue;
            }
            double value = AplAction.AtTarget(ctx, enemy, () => Expression.EvaluateNumeric(hero, ctx));
            if (best == null || (Selection == AplTargetSelection.Min ? value < bestValue : value > bestValue))
            {
                best = enemy;
                bestValue = value;
            }
        }
        return best;
    }

    /// <summary>
    /// Party member among <paramref name="candidates"/>, or null when <see cref="AplTargetSelection.First"/> finds none. Each
    /// candidate is the member <c>member.*</c> reads (<see cref="SimulationContext.AplMember"/>) while the expression reads it.
    /// </summary>
    public PartyMember? SelectMember(Hero hero, SimulationContext ctx, IReadOnlyList<PartyMember> candidates)
    {
        PartyMember? best = null;
        double bestValue = 0;
        foreach (var member in candidates)
        {
            if (Selection == AplTargetSelection.First)
            {
                if (AplAction.AtMember(ctx, member, () => Expression.Evaluate(hero, ctx))) return member;
                continue;
            }
            double value = AplAction.AtMember(ctx, member, () => Expression.EvaluateNumeric(hero, ctx));
            if (best == null || (Selection == AplTargetSelection.Min ? value < bestValue : value > bestValue))
            {
                best = member;
                bestValue = value;
            }
        }
        return best;
    }

    /// <summary>The selection as the visual editor names it on an ability that targets a party member.</summary>
    public static string MemberLabel(AplTargetSelection selection) => selection switch
    {
        AplTargetSelection.First => "First party member where",
        AplTargetSelection.Min => "Party member with the lowest",
        AplTargetSelection.Max => "Party member with the highest",
        _ => throw new ArgumentOutOfRangeException(nameof(selection), selection, null)
    };

    /// <summary>The meaning of a <c>target_if</c> on an ability that targets a party member, in the condition reference.</summary>
    public const string MemberDescription =
        "On an ability that targets a party member, target_if picks among the living members of the party, the hero included, in party order: the dead members for an ability that targets a dead member. In the expression, member.* refers to each member in turn. In the if of the action, it refers to the selected member. With no target_if, the action targets the hero, or the first dead member for an ability that targets a dead member. If no member matches, the action does not run.";

    public override string ToString() => $"{Prefix(Selection)}:{Expression}";
}
