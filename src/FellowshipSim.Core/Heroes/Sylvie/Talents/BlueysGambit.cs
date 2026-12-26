namespace FellowshipSim.Core.Heroes.Sylvie.Talents;

public partial class BlueysGambit : Talent
{
    public const double DamageTaken = 0.95;

    public const int OnSylvieEffectId = 2291;

    public const int OnAllyEffectId = 1422;

    public static readonly AuraDef OnSylvie = AuraDef.Tuned(t => AuraDef.Internal(TalentName, 0, 1,
        StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().DamageTaken)));
    public static readonly AuraDef OnAlly = AuraDef.Tuned(t => AuraDef.Effect(TalentName, OnAllyEffectId,
        modifiers: StatModifier.More(StatType.IncomingDamageMultiplier, t.Of<Tuning>().DamageTaken)));

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        PartyMember? held = null;
        var protect = ((Sylvie)hero).Protect;
        protect.Moved += (ctx, member) =>
        {
            var now = ctx.CurrentTime;
            held?.Actor.Auras.Remove(OnAlly, now);
            held = member;
            if (member == null) return;
            hero.Auras.Remove(OnSylvie, now);
            member.Actor.Auras.Apply(OnAlly, now);
        };
        protect.Recalled += ctx => hero.Auras.Apply(OnSylvie, ctx.CurrentTime);
    }
}
