namespace FellowshipSim.Core.Heroes.Aeona.Talents;

/// <summary>
/// Talent 669: "Your Entropy's Claim now has Deferred Fate: Mass Relay, causing it to heal up to 4 allies for 50% of any
/// damage it deals." Entropy's Claim's ticks heal every living member for <see cref="MassRelayShare"/> of their damage.
/// Combat logs (3ZFzwxmn4JaYqR12 fight 1, the one slice with the talent): 3,084 heals of 1876, 4 at each tick, 0.500 of its
/// damage at the 5th and 95th percentile; the record's 1.1 (<c>Constants.TalentIncreasedDamageToHealingHealMultiplier</c>)
/// is not on them.
/// </summary>
public partial class KarmicDispersion : Talent
{
    /// <summary>The talent's text: "50% of any damage it deals".</summary>
    public const double MassRelayShare = 0.5;

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero) => ((Aeona)hero).EntropysClaim.MassRelayShare = MassRelayShare;
}
