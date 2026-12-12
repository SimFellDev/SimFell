using FellowshipSim.Core.Customization.Gems;
using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Engine;

namespace FellowshipSim.Tests.Functional;

public static class StepVerbs
{
    public static double Seconds(this StepDriver f) => f.Now.TotalSeconds;

    public static void WaitUntil(this StepDriver f, double seconds)
    {
        if (seconds < f.Seconds()) throw new InvalidOperationException($"WaitUntil({seconds:F3}s): the fight is already at {f.Seconds():F3}s");
        f.Wait(seconds - f.Seconds());
    }

    public static Ability Ability(this StepDriver f, string name) =>
        f.Hero.GetAbility(name) ?? throw new ArgumentException(
            $"{f.Hero.Name} has no ability '{name}'. Abilities: {string.Join(", ", f.Hero.Abilities.Select(a => a.Name))}");

    public static void Cast(this StepDriver f, string name, bool? crit = null, EnemyTarget? target = null) =>
        f.Cast(f.Ability(name), crit, target);

    public static CastAttempt TryCast(this StepDriver f, string name, EnemyTarget? target = null) => f.TryCast(f.Ability(name), target);

    public static void CastWhenReady(this StepDriver f, string name, bool? crit = null, EnemyTarget? target = null)
    {
        while (!f.IsReady(name)) f.Wait(Math.Max(f.Hero.GetCooldownRemains(f.Ability(name), f.Now), 0.001));
        f.Cast(name, crit, target);
    }

    public static void HitWith(this StepDriver f, Ability ability, EnemyTarget target) => ability.DealDamage(f.Context, target);

    public static IReadOnlyList<EnemyTarget> Enemies(this StepDriver f) => f.Context.AllEnemies;

    public static void Defeat(this StepDriver f, EnemyTarget enemy) => f.Context.RemoveEnemy(enemy, defeated: true);

    public static void SetHealth(this StepDriver f, double fraction, EnemyTarget? on = null)
    {
        var enemy = on ?? f.Enemy;
        enemy.CurrentHealth = enemy.MaxHealth * fraction;
    }

    public static void Boss(this StepDriver f, bool inCombat)
    {
        f.Context.Boss = inCombat;
        foreach (var enemy in f.Context.AllEnemies) enemy.IsBoss = inCombat;
        foreach (var aura in f.Hero.BossAuras)
        {
            if (inCombat) f.Hero.Auras.Apply(aura, f.Now);
            else f.Hero.Auras.Remove(aura, f.Now);
        }
    }

    public static bool Has(this StepDriver f, AuraDef aura, Actor? on = null) => (on ?? f.Hero).Auras.HasAura(aura, f.Now);

    public static bool HasDebuff(this StepDriver f, string debuff, Actor? on = null) =>
        (on ?? f.Enemy).Auras.Active(f.Now).Any(aura => aura.Name == debuff);

    public static void Apply(this StepDriver f, AuraDef aura, int stacks = 1, Actor? on = null) =>
        (on ?? f.Hero).Auras.Apply(aura, f.Now, setStacks: stacks);

    public static void Remove(this StepDriver f, AuraDef aura, Actor? on = null) => (on ?? f.Hero).Auras.Remove(aura, f.Now);

    public static int Stacks(this StepDriver f, AuraDef aura, Actor? on = null) => (on ?? f.Hero).Auras.GetStacks(aura, f.Now);

    public static double Amount(this StepDriver f, ResourceDef resource)
    {
        SettleRegeneration(f, resource);
        return f.Hero.ResourceAmount(resource);
    }

    public static double Max(this StepDriver f, ResourceDef resource) => f.Hero.Resources.Get(resource).Max;

    public static void Set(this StepDriver f, ResourceDef resource, double amount)
    {
        SettleRegeneration(f, resource);
        f.Hero.Resources.Get(resource).Current = amount;
    }

    private static void SettleRegeneration(StepDriver f, ResourceDef resource)
    {
        if (f.Hero is Core.Heroes.Elarion.Elarion elarion && resource == Core.Heroes.Elarion.Elarion.Focus) elarion.RegenerateFocus(f.Now);
    }

    public static double Amount(this StepDriver f, string resource) => f.Amount(f.Resource(resource));

    public static ResourceDef Resource(this StepDriver f, string name) =>
        f.Hero.ResourceDefs.FirstOrDefault(r => r.Name == name) ?? throw new ArgumentException(
            $"{f.Hero.Name} has no resource '{name}'. Resources: {string.Join(", ", f.Hero.ResourceDefs.Select(r => r.Name))}");

    public static void FillResources(this StepDriver f)
    {
        foreach (var resource in f.Hero.ResourceDefs) f.Set(resource, f.Hero.Resources.Get(resource).Max);
    }

    public static double Haste(this StepDriver f) => f.Hero.GetHaste(f.Now);

    public static double Spirit(this StepDriver f) => f.Hero.SpiritPercent(f.Now);

    public static double Expertise(this StepDriver f) => f.Hero.Expertise(f.Now);

    public static double MainStat(this StepDriver f) => f.Hero.PrimaryAttribute(f.Now);

    public static double Health(this StepDriver f) => f.Hero.MaxHealth(f.Now);

    public static double GemPower(this StepDriver f, GemColor color) => f.Hero.Gems.Single(gem => gem.Color == color).Power;

    public static double CritChance(this StepDriver f) => f.Hero.CritChanceAgainst(f.Enemy, f.Now);

    public static bool IsReady(this StepDriver f, string ability) => f.Hero.IsCooldownReady(f.Ability(ability), f.Now);

    public static bool IsReady<T>(this StepDriver f) where T : Ability => f.IsReady(f.Ability<T>().Name);

    public static int Charges(this StepDriver f, string ability) => f.Hero.CooldownOf(f.Ability(ability)).ChargesAt(f.Now);

    public static int Charges<T>(this StepDriver f) where T : Ability => f.Hero.CooldownOf(f.Ability<T>()).ChargesAt(f.Now);

    public static double AccelerationRate<T>(this StepDriver f) where T : Ability => f.Hero.CooldownRate(f.Ability<T>(), f.Now);

    public static double AccelerationRate(this StepDriver f, string ability) => f.Hero.CooldownRate(f.Ability(ability), f.Now);

    public static double RechargeRemaining<T>(this StepDriver f) where T : Ability
    {
        var cooldown = f.Hero.CooldownOf(f.Ability<T>());
        return cooldown.ChargesAt(f.Now) >= cooldown.MaxCharges ? 0.0 : (cooldown.NextChargeAt - f.Now).TotalSeconds;
    }

    public static void ResetCooldown<T>(this StepDriver f) where T : Ability => f.Hero.CooldownOf(f.Ability<T>()).ResetAll();
}
