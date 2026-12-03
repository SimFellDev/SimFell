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
        void Tick(SimulationContext c)
        {
            var t = c.CurrentTime;
            double period = Constants.DotHotPeriod / (1.0 + xavian.GetHaste(t));
            double left = (_end - t).TotalSeconds;
            if (left <= 0 || _pool <= 0 || c.HeroMember.Health.IsDead)
            {
                _ticking = false;
                return;
            }
            double ticks = Math.Max(1.0, left / period);
            double heal = _pool / ticks;
            _pool -= heal;
            xavian.BrilliantFlash.HealAmount(c, c.HeroMember, heal, periodic: true);
            c.Schedule(SimTime.FromSeconds(period), Tick, TalentName);
        }
        ctx.Schedule(SimTime.FromSeconds(Constants.DotHotPeriod / (1.0 + xavian.GetHaste(now))), Tick, TalentName);
    }

    private SimulationContext? _fight;
    private SimTime _end;
    private double _pool;
    private bool _ticking;
}
