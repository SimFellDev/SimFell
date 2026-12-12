using FellowshipSim.Core.APL;
using FellowshipSim.Engine;
using FellowshipSim.UI.Shared;

namespace FellowshipSim.UI.Apl;

public sealed class ActionListEditor(ISimEngine engine)
{
    public const string BuilderMode = "builder";
    public const string TextMode = "text";

    public AplVocabulary? Vocabulary { get; private set; }
    public IReadOnlyList<ActionList> Lists { get; private set; } = [];
    public IReadOnlySet<int> Open => _open;
    public DragFrom? DragFrom { get; private set; }
    public MessageState Status { get; private set; } = MessageState.None;
    public ExpressionChecks Checks { get; } = new(engine);
    public string ConditionMode { get; set; } = BuilderMode;

    private readonly HashSet<int> _open = [];

    public event Action? Changed;

    public event Action<string>? ConditionModePicked;

    public void PickConditionMode(string mode)
    {
        ConditionMode = mode;
        ConditionModePicked?.Invoke(mode);
    }

    private AplVocabulary RequiredVocabulary => Vocabulary ?? throw new InvalidOperationException("The editor has no vocabulary yet.");

    public void SetVocabulary(AplVocabulary vocabulary)
    {
        Vocabulary = vocabulary;
        Changed?.Invoke();
    }

    public void SetStatus(MessageState status)
    {
        Status = status;
        Changed?.Invoke();
    }

    public void Load(AplVocabulary vocabulary, IReadOnlyList<AplDocumentAction> actions)
    {
        Vocabulary = vocabulary;
        Lists = ActionListModel.ListsOf(vocabulary, actions);
        _open.Clear();
        Changed?.Invoke();
    }

    public void Replace(IReadOnlyList<AplDocumentAction> actions)
    {
        var lists = ActionListModel.ListsOf(RequiredVocabulary, actions).Select(list =>
            Lists.FirstOrDefault(l => l.Name == list.Name) is { } old ? Kept(old, list) : list).ToList();
        if (lists.Count == Lists.Count && lists.Zip(Lists).All(pair => ReferenceEquals(pair.First, pair.Second))) return;
        Lists = lists;
        _open.IntersectWith(lists.SelectMany(l => l.Actions).Select(a => a.Key));
        Changed?.Invoke();
    }

    private static ActionList Kept(ActionList old, ActionList list)
    {
        static bool Same(EditorAction first, EditorAction second) => first with { Key = 0 } == second with { Key = 0 };
        var actions = list.Actions.ToArray();
        var start = 0;
        while (start < actions.Length && start < old.Actions.Count && Same(old.Actions[start], actions[start]))
        {
            actions[start] = old.Actions[start];
            start++;
        }
        for (var end = 1; end <= actions.Length - start && end <= old.Actions.Count - start && Same(old.Actions[^end], actions[^end]); end++)
        {
            actions[^end] = old.Actions[^end];
        }
        return actions.Length == old.Actions.Count && start == actions.Length ? old : list with { Actions = actions };
    }

    public void SetDragFrom(DragFrom? from)
    {
        DragFrom = from;
        Changed?.Invoke();
    }

    private void UpdateList(string listName, Func<IReadOnlyList<EditorAction>, IReadOnlyList<EditorAction>> change) =>
        Lists = Lists.Select(l => l.Name == listName ? l with { Actions = change(l.Actions) } : l).ToList();

    public void Toggle(int key)
    {
        if (!_open.Remove(key)) _open.Add(key);
        Changed?.Invoke();
    }

    public void ToggleAll(string listName, bool show)
    {
        foreach (var action in Lists.First(l => l.Name == listName).Actions)
        {
            if (show) _open.Add(action.Key);
            else _open.Remove(action.Key);
        }
        Changed?.Invoke();
    }

    public void AddAction(string listName)
    {
        var action = EditorAction.New();
        UpdateList(listName, actions => [.. actions, action]);
        _open.Add(action.Key);
        Changed?.Invoke();
    }

    public void MoveAction(string listName, int from, int to)
    {
        UpdateList(listName, actions =>
        {
            if (to < 0 || to >= actions.Count || from == to) return actions;
            var next = actions.ToList();
            var moved = next[from];
            next.RemoveAt(from);
            next.Insert(to, moved);
            return next;
        });
        Changed?.Invoke();
    }

    public void DuplicateAction(string listName, int index)
    {
        var action = Lists.First(l => l.Name == listName).Actions[index];
        var copy = action.Duplicate();
        UpdateList(listName, actions => [.. actions.Take(index + 1), copy, .. actions.Skip(index + 1)]);
        if (_open.Contains(action.Key)) _open.Add(copy.Key);
        Changed?.Invoke();
    }

    public void RemoveAction(string listName, int index)
    {
        var key = Lists.First(l => l.Name == listName).Actions[index].Key;
        UpdateList(listName, actions => actions.Where((_, i) => i != index).ToList());
        _open.Remove(key);
        Changed?.Invoke();
    }

    public void ChangeAction(int key, Func<EditorAction, EditorAction> change)
    {
        Lists = Lists.Select(l => l with { Actions = l.Actions.Select(a => a.Key == key ? change(a) : a).ToList() }).ToList();
        Changed?.Invoke();
    }

    public bool RenameList(string listName, string renamed)
    {
        var vocabulary = RequiredVocabulary;
        if (ActionListModel.ListNameProblem(Lists, renamed, listName) is { } problem)
        {
            SetStatus(MessageState.Error(problem));
            return false;
        }
        Status = MessageState.None;
        Lists = Lists.Select(l => new ActionList(
            l.Name == listName ? renamed : l.Name,
            l.Actions.Select(a => ActionListModel.IsListAction(vocabulary, a) && a.ActionList == listName ? a with { ActionList = renamed } : a).ToList()))
            .ToList();
        Changed?.Invoke();
        return true;
    }

    public void RemoveList(string listName)
    {
        var vocabulary = RequiredVocabulary;
        var runBy = Lists.FirstOrDefault(l => l.Actions.Any(a => ActionListModel.IsListAction(vocabulary, a) && a.ActionList == listName));
        if (runBy != null)
        {
            SetStatus(MessageState.Error($"{ActionListModel.ListTitle(vocabulary, runBy)} has an action naming {listName}. Change that action first."));
            return;
        }
        Status = MessageState.None;
        Lists = Lists.Where(l => l.Name != listName).ToList();
        Changed?.Invoke();
    }

    public bool AddList(string listName)
    {
        if (ActionListModel.ListNameProblem(Lists, listName) is { } problem)
        {
            SetStatus(MessageState.Error(problem));
            return false;
        }
        Status = MessageState.None;
        var action = EditorAction.New();
        Lists = [.. Lists, new ActionList(listName, [action])];
        _open.Add(action.Key);
        Changed?.Invoke();
        return true;
    }
}
