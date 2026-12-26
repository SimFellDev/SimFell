namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

public partial class NaturalProtector : Talent
{
    public const int AbsorbEffectId = 2240;

    public override string Name => TalentName;
    public override int Id => TalentId;

    private Abilities.SafeHaven.Tuning _safeHaven = null!;
    private SimTime _havenEnds;
    private readonly HashSet<PartyMember> _shielded = new();
    private SimulationContext? _fight;

    public override void Bind(Hero hero)
    {
        var sylvie = (Sylvie)hero;
        _safeHaven = sylvie.SafeHaven.Tuned;
        void Shield(SimulationContext ctx, PartyMember member, Ability ability)
        {
            var now = ctx.CurrentTime;
            var amount = Tuned.TargetAbsorbIntellectCoefficient * hero.PrimaryAttribute(now) * (1.0 + hero.Expertise(now));
            ctx.ApplyAbsorb(member, hero, AbsorbEffectId, amount, Tuned.TargetAbsorbDuration, Tuned.TargetAbsorbAbsorbDamageMitigation, ability);
        }
        sylvie.IronleafWard.Warded += (ctx, member) => Shield(ctx, member, sylvie.IronleafWard);

        void Gained(Aura aura, int before, PartyMember member)
        {
            if (before != 0 || aura.LogId != Abilities.SafeHaven.Buff.LogId || _fight is not { } ctx) return;
            if (Entered(ctx.CurrentTime, member)) Shield(ctx, member, sylvie.SafeHaven);
        }
        hero.FightBegun += ctx =>
        {
            _fight = ctx;
            _havenEnds = SimTime.Zero;
            _shielded.Clear();
            foreach (var member in ctx.Party)
                if (!member.IsHero) member.Actor.Auras.OnGained += (aura, before, _) => Gained(aura, before, member);
        };
        hero.Auras.OnGained += (aura, before, _) =>
        {
            if (_fight?.HeroMember is { } member) Gained(aura, before, member);
        };
    }

    private bool Entered(SimTime now, PartyMember member)
    {
        if (now >= _havenEnds)
        {
            _havenEnds = now + SimTime.FromSeconds(_safeHaven.AbilityDuration);
            _shielded.Clear();
        }
        return _shielded.Add(member);
    }
}
