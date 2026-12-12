namespace FellowshipSim.Core.APL;

public enum AplListAction
{
    Run,
    Call,
}

public static class AplListActions
{
    public const string RunName = "run_action_list";
    public const string CallName = "call_action_list";

    public static string Name(this AplListAction action) => action == AplListAction.Run ? RunName : CallName;

    public static string Description(this AplListAction action) => action == AplListAction.Run
        ? "Runs the named list. The actions after this action do not run."
        : "Runs the named list. If the list casts nothing, the next action runs.";

    public static AplListAction? Parse(string name) => name switch
    {
        RunName => AplListAction.Run,
        CallName => AplListAction.Call,
        _ => null
    };
}

public sealed class AplActionLists(IReadOnlyDictionary<string, List<AplAction>> lists)
{
    public IReadOnlyDictionary<string, List<AplAction>> Lists { get; } = lists;

    public IReadOnlyList<AplAction> Actions => Default ?? [];

    public List<AplAction>? Default => Named(AplActionLine.DefaultList);

    public List<AplAction>? Named(string name) => Lists.GetValueOrDefault(name);

    public AplProgram Bind(Hero hero) => AplProgram.Bind(this, hero);

    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<Hero, AplProgram> _bound = new();

    public bool TryAct(Hero hero, SimulationContext ctx) => Program(hero).TryAct(ctx);

    public SimTime NextDecision(Hero hero, SimulationContext ctx) => Program(hero).NextDecision(ctx);

    private AplProgram Program(Hero hero) => _bound.TryGetValue(hero, out var program) ? program : _bound.GetValue(hero, Bind);
}
