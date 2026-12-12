using FellowshipSim.Core.Heroes.Gunde.Abilities;

namespace FellowshipSim.Core.Heroes.Gunde.Talents;

public partial class SunderedFlesh : Talent
{
    public const int DamageEffectId = 3209;
    public const string DamageName = "Sundering Flesh";
    private static readonly TallyName DamageTallyName = TallyName.Of(DamageName);

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var gunde = (Gunde)hero;
        gunde.SunderedFleshCheck = (ctx, target, held) =>
        {
            if (target.IsTrainingDummy || target.IsSleeping || target.MaxHealth <= 0) return;
            var health = target.CurrentHealth;
            if (health <= 0.0 || health >= held) return;
            ctx.ApplyDamage(gunde, target, health + 1.0, LogIds.Effect(DamageEffectId), DamageTallyName, canCrit: false, 0.0, 1.0, forcedCrit: false);
        };
    }
}
