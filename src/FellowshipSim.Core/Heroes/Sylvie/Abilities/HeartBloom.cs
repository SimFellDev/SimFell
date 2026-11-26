namespace FellowshipSim.Core.Heroes.Sylvie.Abilities;

/// <summary>
/// Ability 1075: "Conjure a Heart Bloom at your side that stores 12% of all Flutterfly healing you do inside it. Every 2
/// seconds, the Heart Bloom releases a pulse, healing all allies within 4000 radius for an amount equal to the healing it has
/// stored. Lasts 16 seconds. Heart Bloom spawns 4 Boomshrooms when it withers." 45 s, 118 Mana. Combat logs: each pulse heals
/// each member for the same amount, <see cref="StoreScalar"/> of the Flutterfly Healing's <c>amount + overheal</c> since
/// the cast, the store kept from pulse to pulse, with no crit and no spread (0 crits in 28,834 heals over the 21 Sylvie
/// slices; mThk4v1f8WGbBd7Q fight 1, v8rhNxVc3PwDqzBA fight 4 and dBgbn8wD1RxL7Kma fight 9 at 0.0800 with Flower Power at
/// every pulse read). The pulses come every 2.00 s with no haste (2.004 to 2.010 s apart in those fights).
/// </summary>
public partial class HeartBloom : SylvieAbility
{
    /// <summary>The ability's <c>Duration</c> over its <c>TickInterval</c>: 8 pulses.</summary>
    public const int Pulses = (int)(AbilityDuration / AbilityPeriod);

    /// <summary>
    /// The mean count of members a pulse heals: 28,834 Heart Bloom heals over 963 casts of 8 pulses in the 21 Sylvie slices
    /// (3.74; xkGbdm8aNDwTcgjF fight 17: 1,561 heals, 52 casts; p8VJDcBdxa7ghqG3 fight 124). A member out of the 4000 radius
    /// takes none.
    /// </summary>
    public const double MembersPerPulse = 3.74;

    /// <summary>The share of Flutterfly Healing a bloom stores: 0.12, or Flower Power's 0.08.</summary>
    public double StoreScalar { get; set; } = Constants.AccumulatedHealScalar;

    /// <summary>The factor of a bloom's n-th pulse (from 0): In Bloom's 1.5 on the first four.</summary>
    public Func<int, double> PulseFactor { get; set; } = _ => 1.0;

    /// <summary>Raised for each member a pulse heals (Unyielding Bloom).</summary>
    public event Action<SimulationContext, PartyMember, HealingDone>? PulseHealed;

    /// <summary>Raised as a bloom withers (Nurtured Haven).</summary>
    public event Action<SimulationContext>? Withered;

    private readonly List<Bloom> _blooms = new();

    public HeartBloom(Sylvie owner) : base(owner, AbilityId, AbilityName, AbilityCategory)
    {
        ManaCost = AbilityCost;
        SetCooldown(AbilityCooldown);
        owner.FlutterflyHealed += (_, _, done) =>
        {
            for (int i = 0; i < _blooms.Count; i++) _blooms[i].Stored += done.Raw * StoreScalar;
        };
    }

    /// <summary>Gives the ability <paramref name="charges"/> charges and Haste on its cooldown (Flower Power).</summary>
    public void WithCharges(int charges)
    {
        SetCooldown(AbilityCooldown, charges);
        ChargesRechargeWithHaste = true;
    }

    /// <summary>The healing stored in the blooms alive now.</summary>
    public double Stored
    {
        get
        {
            double sum = 0;
            foreach (var b in _blooms) sum += b.Stored;
            return sum;
        }
    }

    public override void Execute(SimulationContext ctx, EnemyTarget target)
    {
        PayMana(ctx);
        TriggerCooldown(ctx);
        var bloom = new Bloom();
        _blooms.Add(bloom);
        for (int n = 1; n <= Pulses; n++)
        {
            int pulse = n - 1;
            bool last = n == Pulses;
            ctx.Schedule(SimTime.FromSeconds(n * AbilityPeriod), c =>
            {
                Pulse(c, bloom, pulse);
                if (last) Wither(c, bloom);
            }, AbilityName);
        }
    }

    private void Pulse(SimulationContext ctx, Bloom bloom, int pulse)
    {
        double amount = bloom.Stored * PulseFactor(pulse);
        if (amount <= 0) return;
        var members = AreaMembers(ctx, MembersPerPulse);
        for (int i = 0; i < members.Count; i++)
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
