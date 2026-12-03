using FellowshipSim.Core.Heroes.Rime.Abilities;

namespace FellowshipSim.Core.Heroes.Rime.Talents;

public partial class CascadingBlitz : Talent
{

    public override string Name => TalentName;
    public override int Id => TalentId;

    public override void Bind(Hero hero)
    {
        var swallows = hero.GetAbility<FrostSwallows>();
        if (swallows == null) return;
        hero.OnResourceGained += (resource, amount, from, ctx) =>
        {
            if (resource != Rime.Anima || from == null || !hero.Auras.HasAura(IceBlitz.Buff, ctx.CurrentTime)) return;
            for (int i = 0; i < (int)amount; i++)
            {
                var enemy = ctx.Outcomes.ChooseTarget(swallows.DamageLogId, ctx.ActiveEnemies, ctx, preferred: from);
                if (enemy != null) swallows.Attack(ctx, enemy, 1);
            }
        };
    }
}
