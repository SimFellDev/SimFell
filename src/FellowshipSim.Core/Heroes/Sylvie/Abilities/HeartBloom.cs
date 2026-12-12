namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

public partial class HeartBloom : SylvieAbility
{
    public const int Pulses = (int)(AbilityDuration / AbilityPeriod);

    public const double MembersPerPulse = 3.74;

    public double StoreScalar { get; set; } = Constants.AccumulatedHealScalar;

    public Func<int, double> PulseFactor { get; set; } = _ => 1.0;

    public event Action<SimulationContext, PartyMember, HealingDone>? PulseHealed;

    public event Action<SimulationContext>? Withered;

    private readonly List<Bloom> _blooms = new();

    public HeartBloom(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ManaCost = AbilityCost;
        SetCooldown(AbilityCooldown);
        owner.FlutterflyHealed += (_, _, done) =>
        {
            for (var i = 0; i < _blooms.Count; i++) _blooms[i].Stored += done.Raw * StoreScalar;
        };
    }

    public void WithCharges(int charges)
    {
        SetCooldown(AbilityCooldown, charges);
        ChargesRechargeWithHaste = true;
    }

    public double Stored
    {
        get
        {
            var sum = 0.0;
            foreach (var bloom in _blooms) sum += bloom.Stored;
            return sum;
        }
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        TriggerCooldown(ctx);
        var bloom = new Bloom();
        _blooms.Add(bloom);
        for (var n = 1; n <= Pulses; n++)
        {
            var pulse = n - 1;
            var last = n == Pulses;
            ctx.Schedule(SimTime.FromSeconds(n * AbilityPeriod), c =>
            {
                Pulse(c, bloom, pulse);
                if (last) Wither(c, bloom);
            }, AbilityName);
        }
    }

    private void Pulse(SimulationContext ctx, Bloom bloom, int pulse)
    {
        var amount = bloom.Stored * PulseFactor(pulse);
        if (amount <= 0) return;
        var members = AreaMembers(ctx, MembersPerPulse);
        for (var i = 0; i < members.Count; i++)
        {
            var done = HealAmount(ctx, members[i], amount);
            PulseHealed?.Invoke(ctx, members[i], done);
        }
    }

    private void Wither(SimulationContext ctx, Bloom bloom)
    {
        _blooms.Remove(bloom);
        Sylvie.Shroomsplosion.Bud(ctx, Constants.AmountOfBoomshrooms);
        Withered?.Invoke(ctx);
    }

    internal void ResetState() => _blooms.Clear();

    private sealed class Bloom
    {
        public double Stored;
    }
}
