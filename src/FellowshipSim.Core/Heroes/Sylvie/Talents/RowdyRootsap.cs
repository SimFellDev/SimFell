using FellowshipSim.Core.Heroes.Sylvie.Abilities;

namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

/// <summary>
/// Talent 196: "Your Enfeebling Rootsap causes the target and all enemies within a 700 radius of the target to have 50% reduced
/// Attack Speed and 50% reduced Movement Speed while active." Effect 2309 (its part 3129: AttackSpeed divided by 2) on the
/// target, for Enfeebling Rootsap's 10 s. UNVERIFIED: the other enemies within 700.
/// </summary>
public partial class RowdyRootsap : Talent
{
    public const int DebuffEffectId = 2309;

    public static readonly AuraDef Debuff = AuraDef.Effect(TalentName, DebuffEffectId, EnfeeblingRootsap.Constants.TurretChannelDuration,
        modifiers: StatModifier.More(StatType.AttackSpeed, 1.0 / Constants.AttackSpeedDivider));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        hero.OnCastCompleted += (ability, target, now) =>
        {
            if (ability is EnfeeblingRootsap && target != null) target.Auras.Apply(Debuff, now);
        };
    }
}
