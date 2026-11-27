using FellowshipSim.Core.Domain;

namespace FellowshipSim.Core.Dungeons.Affixes;

/// <summary>
/// Dungeon affix 25: "Periodically, players will charge up with red lightning for 8 seconds, after which a massive bolt
/// strikes all players [...] Players who survive the massive bolt are granted Storm's Fury for 20 seconds, granting +20%
/// critical strike chance."
/// <list type="bullet">
/// <item>The charge comes every <see cref="Constants.SpawnPeriodMin"/> to <see cref="Constants.SpawnPeriodMax"/> seconds
/// of the run, uniform, from the run's start and again from each charge (<see cref="ModifierTimer"/>; Blueprint
/// GA_DungeonModifier_StormShield, ability 1946: WaitForModifierTrigger at ubergraph 4410, with no pause). A charge due in
/// a boss fight waits for the boss's window. Logs: the first Storm's Fury comes 67.1 s to 78.7 s
/// into the run, and Storm's Fury follows Storm's Fury at least 59.1 s later (median 67 s), out of combat and in boss
/// fights as well (Ab1yCxVcNBHPz6t8 fight 7: 20 bolts, 7 in boss fights; CwmX2Tb8GA6hyc1v fight 8: 18 bolts, 5).</item>
/// <item>The charge gives the hero Storm Shield (<see cref="StormShieldDuration"/> s), and in a fight with incoming damage
/// each living member of <see cref="ShieldsMember"/> as well. The bolt strikes
/// <see cref="Constants.CountdownTimer"/> s later (logs: 8.01 s, median, in each of the 9 downloaded fights with the
/// affix), and gives the hero Storm's Fury: <see cref="StormsFuryCritChance"/> crit chance for
/// <see cref="StormsFuryDuration"/> s, one stack, refreshed by a new one (effect 2699, ubergraph offset 5217).</item>
/// </list>
/// </summary>
public sealed partial class StormShield : DungeonAffix
{
    public override int Id => AffixId;
    public override string Name => AffixName;

    /// <summary>The name of the bolt's hit.</summary>
    public const string BoltName = "Storm Shield: Lightning Strike";

    /// <summary>
    /// The bolt's damage before the difficulty scale and the split among linked players: row <c>StormShield.BaseDamage</c> of
    /// <c>CT_DungeonModifiers</c>, preset EnemyMagicalDirect (effect 2701). The divisor is the members linked, UNVERIFIED in the
    /// binary. Logs: a player apart takes the bolt whole (253,685 in 3ZFzwxmn4JaYqR12 fight 1 at 97.9 s, against 249,575), and
    /// the median unmitigated amount of a member in the bolts on four members is 0.985 times this over four at difficulty 44
    /// (Hzc78X3TFPvMVnhb fight 3, 21 bolts) and 1.018 times at difficulty 47 (VTghN4MvYn73PW9k fight 1, 23 bolts).
    /// </summary>
    public const double BoltDamage = Constants.BaseDamage;

    /// <summary>
    /// Storm Shield (effect 2700) on the hero through the charge, with the damage taken of effect 2698
    /// (<c>GE_DungeonModifier_StormShield_ShieldBuff_DR</c>, its one modifier: IncomingDamageMultiplier MultiplyCompound, row
    /// <c>StormShield.ShieldBuff.IncomingDamageMultiplier</c>). GA_DungeonModifier_StormShield applies 2698 with 2700 to every
    /// player (ubergraph 762 and 904), with no link condition, and removes it after the bolt (3645), so the bolt reads it too.
    /// The logs have 2700 alone (1002700). Logs: every enemy hit on a player under 1002700 has twice the engine's damage
    /// after mitigation without the term, physical and magical (Helena's 18 fights: 2,386 hits, Storm Shield: Lightning
    /// Strike, Attack, Bite, Peck; Meiko's 16 fights: 1,205 hits).
    /// </summary>
    public static readonly AuraDef Shield = AuraDef.Effect(AffixName, StormShieldEffectId, StormShieldDuration,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, Constants.ShieldBuffIncomingDamageMultiplier));

    /// <summary>
    /// True for a member other than the hero that has <see cref="Shield"/> from the charge, in a fight with
    /// <see cref="AffixRun.IncomingDamage"/>: a member that takes damage and has no <see cref="PartyMember.TankShares"/>. The
    /// game applies 2698 to every player (ubergraph 762, 904). A tank member's shares were measured over its hits with
    /// Storm Shield among them, so the shares have it. Logs: a DPS member's damage before the absorbs over the unmitigated
    /// amount under 1002700 is 0.62 against 0.77 without it (xkGbdm8aNDwTcgjF fight 17), 0.50 against 0.69
    /// (Hzc78X3TFPvMVnhb fight 3) and 0.48 against 0.69 (Prvc4XmbdHBaVRKy fight 12)
    /// (data/research/tank-healer/healer-sim-deaths/auras.txt).
    /// </summary>
    public static bool ShieldsMember(PartyMember member) => !member.IsHero && member.TakesDamage && member.TankShares == null;

    /// <summary>Storm's Fury (effect 2699) on the hero after the bolt.</summary>
    public static readonly AuraDef StormsFury = AuraDef.Effect("Storm's Fury", StormsFuryEffectId, StormsFuryDuration,
        modifiers: StatModifier.Add(StatType.CritChance, StormsFuryCritChance));

    internal override void Begin(AffixRun run)
    {
        void Bolt(SimulationContext c)
        {
            // The bolt's damage is BaseDamage over the players linked within LinkMaxDistance (ability 1946, ApplyDamage ubergraph
            // 4677 to 5134); a sim has no positions, so every living member is linked.
            var living = run.Living.ToList();
            foreach (var member in living)
            {
                run.Hit(member, AffixAbilityId, BoltName, BoltDamage, EffectCalculationPresets.EnemyMagicalDirect, living.Count);
            }
            run.Hero.Auras.Apply(StormsFury, c.CurrentTime);
        }
        _ = new ModifierTimer(run, Constants.SpawnPeriodMin, Constants.SpawnPeriodMax, paused: false, c =>
        {
            run.Hero.Auras.Apply(Shield, c.CurrentTime);
            if (run.IncomingDamage)
            {
                foreach (var member in run.Living)
                {
                    if (ShieldsMember(member)) member.Actor.Auras.Apply(Shield, c.CurrentTime);
                }
            }
            c.Schedule(SimTime.FromSeconds(Constants.CountdownTimer), Bolt, "Storm Shield: Lightning Strike");
        });
    }
}
