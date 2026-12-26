using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Engine;

internal sealed class MeasureRecorder : IFightRecorder
{
    private readonly RequiredHealing _required = new();
    private double[] _healingSeconds = [];
    private bool _external;

    public MeasureRecorder(Hero hero)
    {
        if (hero.Record.Role != Role.Healer) return;
        hero.OnHealingDone += (heal, _, member, ctx) => AddHealing(member, heal.Amount, ctx);
        hero.OnAbsorbed += (_, member, amount, ctx) => AddHealing(member, amount, ctx);
        hero.OnAbsorbApplied += (_, _, _) => HasHealing = true;
    }

    public double Ehrps { get; private set; }

    public double Hps { get; private set; }

    public double UnmitigatedDamage { get; private set; }

    public double DamageTaken { get; private set; }

    public bool HasEhrps { get; private set; }

    public bool HasHealing { get; private set; }

    public void BeginChunk()
    {
        HasEhrps = HasHealing = false;
        UnmitigatedDamage = DamageTaken = 0;
    }

    public void Begin(int fight, int seconds)
    {
        _required.Begin();
        _external = false;
        if (_healingSeconds.Length == seconds) Array.Clear(_healingSeconds);
        else _healingSeconds = new double[seconds];
    }

    public void WatchTargets(SimulationContext ctx)
    {
        if (ctx.ExternalHealing is not { } external) return;
        _external = true;
        var hero = ctx.HeroMember;
        hero.DamageTaken += (_, taken, _, _) =>
        {
            _required.Take(taken.Amount, taken.OthersAbsorbed);
            UnmitigatedDamage += taken.Unmitigated;
            DamageTaken += taken.Amount + taken.Absorbed - taken.Staggered;
        };
        hero.HealingTaken += (member, heal, source, _, _) => _required.Heal(heal.Amount, ReferenceEquals(source, member.Actor), member.Health.Share >= 1.0);
        hero.SelfDamageTaken += (_, lost, absorbed, _) =>
        {
            _required.Take(lost);
            DamageTaken += lost + absorbed;
        };
        hero.Died += (_, _) => _required.Clear();
        hero.Revived += (_, _) => _required.Clear();
        external.Prevented += (member, amount, _) => _required.Heal(amount, own: false, full: member.Health.Share >= 1.0);
    }

    public void End(SimTime duration, double targetSeconds, double bossSeconds, IReadOnlyList<PartyEnemy>? party)
    {
        var lengthSeconds = Math.Max(1.0, duration.TotalSeconds);
        Ehrps = _external ? _required.PerSecond(lengthSeconds) : 0;
        HasEhrps |= _external;
        var seconds = Math.Min(_healingSeconds.Length, (int)Math.Ceiling(duration.TotalSeconds));
        var healed = 0.0;
        for (var i = 0; i < seconds; i++) healed += _healingSeconds[i];
        Hps = healed / lengthSeconds;
    }

    private void AddHealing(PartyMember member, double amount, SimulationContext ctx)
    {
        HasHealing = true;
        if (!member.TakesDamage || _healingSeconds.Length == 0) return;
        _healingSeconds[Math.Clamp((int)ctx.CurrentTime.TotalSeconds, 0, _healingSeconds.Length - 1)] += amount;
    }
}
