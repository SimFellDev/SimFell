using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests.Functional;

public static class StepVerbs
{
    public static double Seconds(this StepDriver fight) => fight.Now.TotalSeconds;

    public static void WaitUntil(this StepDriver fight, double seconds)
    {
        if (seconds < fight.Seconds()) throw new InvalidOperationException($"WaitUntil({seconds:F3}s): the fight is already at {fight.Seconds():F3}s");
        fight.Wait(seconds - fight.Seconds());
    }

    public static Ability Ability(this StepDriver fight, string name) =>
        fight.Hero.GetAbility(name) ?? throw new ArgumentException(
            $"{fight.Hero.Name} has no ability '{name}'. Abilities: {string.Join(", ", fight.Hero.Abilities.Select(a => a.Name))}");

    public static void Cast(this StepDriver fight, string name, bool? crit = null, EnemyTarget? target = null) =>
        fight.Cast(fight.Ability(name), crit, target);

    public static CastAttempt TryCast(this StepDriver fight, string name, EnemyTarget? target = null) => fight.TryCast(fight.Ability(name), target);

    public static void CastWhenReady(this StepDriver fight, string name, bool? crit = null, EnemyTarget? target = null)
    {
        while (!fight.IsReady(name)) fight.Wait(Math.Max(fight.Hero.GetCooldownRemains(fight.Ability(name), fight.Now), 0.001));
        fight.Cast(name, crit, target);
    }

    public static void HitWith(this StepDriver fight, Ability ability, EnemyTarget target) => ability.DealDamage(fight.Context, target);

    public static IReadOnlyList<EnemyTarget> Enemies(this StepDriver fight) => fight.Context.AllEnemies;

    public static void Defeat(this StepDriver fight, EnemyTarget enemy) => fight.Context.RemoveEnemy(enemy, defeated: true);

    public static void SetHealth(this StepDriver fight, double fraction, EnemyTarget? on = null)
    {
        var enemy = on ?? fight.Enemy;
        enemy.CurrentHealth = enemy.MaxHealth * fraction;
    }

    public static void Boss(this StepDriver fight, bool inCombat)
    {
        fight.Context.Boss = inCombat;
        foreach (var enemy in fight.Context.AllEnemies) enemy.IsBoss = inCombat;
        foreach (var aura in fight.Hero.BossAuras)
        {
            if (inCombat) fight.Hero.Auras.Apply(aura, fight.Now);
            else fight.Hero.Auras.Remove(aura, fight.Now);
        }
    }

    public static bool Has(this StepDriver fight, AuraDef aura, Actor? on = null) => (on ?? fight.Hero).Auras.HasAura(aura, fight.Now);

    public static bool HasDebuff(this StepDriver fight, string debuff, Actor? on = null) =>
        (on ?? fight.Enemy).Auras.Active(fight.Now).Any(aura => aura.Name == debuff);

    public static void Apply(this StepDriver fight, AuraDef aura, int stacks = 1, Actor? on = null) =>
        (on ?? fight.Hero).Auras.Apply(aura, fight.Now, setStacks: stacks);

    public static void Remove(this StepDriver fight, AuraDef aura, Actor? on = null) => (on ?? fight.Hero).Auras.Remove(aura, fight.Now);

    public static int Stacks(this StepDriver fight, AuraDef aura, Actor? on = null) => (on ?? fight.Hero).Auras.GetStacks(aura, fight.Now);

    public static double Amount(this StepDriver fight, ResourceDef resource)
    {
        SettleRegeneration(fight, resource);
        return fight.Hero.ResourceAmount(resource);
    }

    public static double Max(this StepDriver fight, ResourceDef resource) => fight.Hero.Resources.Get(resource).Max;

    public static void Set(this StepDriver fight, ResourceDef resource, double amount)
    {
        SettleRegeneration(fight, resource);
        fight.Hero.Resources.Get(resource).Current = amount;
    }

    private static void SettleRegeneration(StepDriver fight, ResourceDef resource)
    {
        if (fight.Hero is Core.Heroes.Elarion.Elarion elarion && resource == Core.Heroes.Elarion.Elarion.Focus) elarion.RegenerateFocus(fight.Now);
    }

    public static double Amount(this StepDriver fight, string resource) => fight.Amount(fight.Resource(resource));

    public static ResourceDef Resource(this StepDriver fight, string name) =>
        fight.Hero.ResourceDefs.FirstOrDefault(r => r.Name == name) ?? throw new ArgumentException(
            $"{fight.Hero.Name} has no resource '{name}'. Resources: {string.Join(", ", fight.Hero.ResourceDefs.Select(r => r.Name))}");

    public static void FillResources(this StepDriver fight)
    {
        foreach (var resource in fight.Hero.ResourceDefs) fight.Set(resource, fight.Hero.Resources.Get(resource).Max);
    }

    public static double Haste(this StepDriver fight) => fight.Hero.GetHaste(fight.Now);

    public static double Spirit(this StepDriver fight) => fight.Hero.SpiritPercent(fight.Now);

    public static double Expertise(this StepDriver fight) => fight.Hero.Expertise(fight.Now);

    public static double MainStat(this StepDriver fight) => fight.Hero.PrimaryAttribute(fight.Now);

    public static double Health(this StepDriver fight) => fight.Hero.MaxHealth(fight.Now);

    public static double GemPower(this StepDriver fight, GemColor color) => fight.Hero.Gems.Single(gem => gem.Color == color).Power;

    public static double CritChance(this StepDriver fight) => fight.Hero.CritChanceAgainst(fight.Enemy, fight.Now);

    public static bool IsReady(this StepDriver fight, string ability) => fight.Hero.IsCooldownReady(fight.Ability(ability), fight.Now);

    public static bool IsReady<T>(this StepDriver fight) where T : Ability => fight.IsReady(fight.Ability<T>().Name);

    public static int Charges(this StepDriver fight, string ability) => fight.Hero.CooldownOf(fight.Ability(ability)).ChargesAt(fight.Now);

    public static int Charges<T>(this StepDriver fight) where T : Ability => fight.Hero.CooldownOf(fight.Ability<T>()).ChargesAt(fight.Now);

    public static double AccelerationRate<T>(this StepDriver fight) where T : Ability => fight.Hero.CooldownRate(fight.Ability<T>(), fight.Now);

    public static double AccelerationRate(this StepDriver fight, string ability) => fight.Hero.CooldownRate(fight.Ability(ability), fight.Now);

    public static double RechargeRemaining<T>(this StepDriver fight) where T : Ability
    {
        var cooldown = fight.Hero.CooldownOf(fight.Ability<T>());
        return cooldown.ChargesAt(fight.Now) >= cooldown.MaxCharges ? 0.0 : (cooldown.NextChargeAt - fight.Now).TotalSeconds;
    }

    public static void ResetCooldown<T>(this StepDriver fight) where T : Ability => fight.Hero.CooldownOf(fight.Ability<T>()).ResetAll();
}
