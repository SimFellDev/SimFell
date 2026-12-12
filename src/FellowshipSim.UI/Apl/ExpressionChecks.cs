using FellowshipSim.Core.APL;
using FellowshipSim.Engine;

namespace FellowshipSim.UI.Apl;

public sealed class ExpressionChecks(ISimEngine engine)
{
    private readonly Dictionary<ExpressionCheckKey, Task<AplExpressionCheck?>> _checks = [];

    public Task<AplExpressionCheck?> Get(string hero, string text)
    {
        lock (_checks)
        {
            if (!_checks.TryGetValue(new ExpressionCheckKey(hero, text), out var check)) _checks[new ExpressionCheckKey(hero, text)] = check = Load(hero, text);
            return check;
        }
    }

    public Task<AplExpressionCheck?> GetList(string hero, string text) => Load(() => engine.CheckActionListAsync(hero, text));

    private Task<AplExpressionCheck?> Load(string hero, string text) => Load(() => engine.CheckExpressionAsync(hero, text));

    private static async Task<AplExpressionCheck?> Load(Func<Task<AplExpressionCheck?>> check)
    {
        try
        {
            return await check();
        }
        catch (Exception)
        {
            return null;
        }
    }
}
