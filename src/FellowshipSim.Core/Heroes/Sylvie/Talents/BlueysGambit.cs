namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

/// <summary>
/// Talent 26: "While your Blue Flutterfly is following you, you take 5% reduced damage. While your Blue Flutterfly is following
/// another player, they take 5% reduced damage." Effect 2291 on Sylvie (from Fluttercall: Embrace) and effect 1422 on the
/// protected ally, each IncomingDamageMultiplier MultiplyCompound 0.95 (effect 1486's <c>BonusDamageReduction</c>).
/// </summary>
public partial class BlueysGambit : Talent
{
    public const double DamageTaken = 0.95;

    public static readonly AuraDef OnSylvie = AuraDef.Effect(TalentName, 2291, modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, DamageTaken));
    public static readonly AuraDef OnAlly = AuraDef.Effect(TalentName, 1422, modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, DamageTaken));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        PartyMember? held = null;
        ((Sylvie)hero).Protect.Moved += (ctx, member) =>
        {
            var now = ctx.CurrentTime;
            held?.Actor.Auras.Remove(OnAlly, now);
            held = member;
            if (member == null) hero.Auras.Apply(OnSylvie, now);
            else
            {
                hero.Auras.Remove(OnSylvie, now);
                member.Actor.Auras.Apply(OnAlly, now);
            }
        };
    }
}
