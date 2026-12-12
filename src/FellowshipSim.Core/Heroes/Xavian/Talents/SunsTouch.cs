using FellowshipSim.Core.Heroes.Xavian.Abilities;

namespace FellowshipSim.Core.Heroes.Xavian.Talents;

public partial class SunsTouch : Talent
{
    public const int DotEffectId = 2725;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var xavian = (Xavian)hero;
        var dot = new XavianDot(xavian, DotEffectId, TalentName, Constants.DotHotPeriod, Constants.DotHotDuration);
        hero.Register(dot.Debuff);
        xavian.BrilliantFlash.Dealt += (ctx, enemy, dealt) => dot.Apply(ctx, enemy, dealt * Constants.DotHotDirectValueToPeriodicValueScaler);
        xavian.BrilliantFlash.SelfHealed += (ctx, done) => AddHeal(ctx, xavian, done.Amount * Constants.DotHotDirectValueToPeriodicValueScaler);
    }

    private void AddHeal(SimulationContext ctx, Xavian xavian, double amount)
    {
        if (amount <= 0) return;
        var now = ctx.CurrentTime;
        if (_fight != ctx || now >= _end) _pool = 0;
        _pool += amount;
        _end = now + SimTime.FromSeconds(Constants.DotHotDuration);
        if (_fight == ctx && _ticking) return;
        _fight = ctx;
        _ticking = true;
        void Tick(SimulationContext tickContext)
        {
            var tickTime = tickContext.CurrentTime;
            var period = Constants.DotHotPeriod / (1.0 + xavian.GetHaste(tickTime));
            var left = (_end - tickTime).TotalSeconds;
            if (left <= 0 || _pool <= 0 || tickContext.HeroMember.Health.IsDead)
            {
                _ticking = false;
                return;
            }
            var ticks = Math.Max(1.0, left / period);
            var heal = _pool / ticks;
            _pool -= heal;
            xavian.BrilliantFlash.HealAmount(tickContext, tickContext.HeroMember, heal, periodic: true);
            tickContext.Schedule(SimTime.FromSeconds(period), Tick, TalentName);
        }
        ctx.Schedule(SimTime.FromSeconds(Constants.DotHotPeriod / (1.0 + xavian.GetHaste(now))), Tick, TalentName);
    }

    private SimulationContext? _fight;
    private SimTime _end;
    private double _pool;
    private bool _ticking;
}
