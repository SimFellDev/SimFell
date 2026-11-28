using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;

namespace FellowshipSim.Tests;

/// <summary>
/// The creature ability slots, the settings tables and the difficulty scale that FellowshipSim.Codex.Generators writes from the
/// Codex export of build 26320967: each value as a number.
/// </summary>
public class CreatureAbilityTests
{
    private static CreatureAbilitySlot Slot(int creature, int ability) =>
        GameCreatures.ById(creature)!.Abilities.Single(s => s.AbilityId == ability);

    private static IEnumerable<CodexCreature> DungeonCreatures => GameCreatures.All.Where(c => c.FoundIn.Count > 0);

    [Fact]
    public void Barbarous_Lasher_Has_Its_Attributes()
    {
        var lasher = GameCreatures.ById(128)!;
        Assert.Equal("Barbarous Lasher", lasher.Name);
        Assert.Equal(120, lasher.Strength);
        Assert.Equal(120, lasher.Agility);
        Assert.Equal(120, lasher.Intellect);
        Assert.Equal(0, lasher.Armor);
        Assert.Equal(0, lasher.Resist);
        Assert.Equal(120, BarbarousLasherGameCreature.STRENGTH);
        Assert.Equal([155, 732, 142], lasher.Passives);
        Assert.Equal(3, lasher.Abilities.Count);
    }

    [Fact]
    public void Barbarous_Lashers_Attack_Is_An_Auto_Attack_On_The_Threat_Target()
    {
        var attack = Slot(128, 610);
        Assert.Equal("Attack", attack.AbilityName);
        Assert.Equal("AIPhase.DefaultCombat", attack.PhaseTag);
        Assert.Equal(0, attack.Priority);
        Assert.Equal(CreatureActivation.TimerBased, attack.Activation);
        Assert.Equal(SlotTimer.Of(3), attack.Cooldown);
        Assert.True(attack.InitialCooldown.IsDisabled);
        Assert.True(attack.AutoAttack);
        Assert.Equal(650, attack.Range);
        Assert.Equal(0, attack.CastTime);
        Assert.Equal(CreatureTargetAcquisition.AIThreat, attack.Target!.Acquisition);
        Assert.Equal(CreatureTargetSelection.Threat, attack.Target.Selection);
        Assert.Equal(CreatureThreatMode.ThreatSorted, attack.Target.ThreatMode);
        Assert.Equal(1, attack.Target.MinTargets);
        Assert.Equal(1, attack.Target.MaxTargets);
        var hit = Assert.Single(attack.Hits);
        Assert.Equal(733, hit.EffectId);
        Assert.Equal(2.97, hit.Coefficient);
        Assert.Equal(CreatureAttribute.Strength, hit.Attribute);
        Assert.Equal(DamageSchool.Physical, hit.School);
        Assert.Equal(0.2, hit.Spread);
        Assert.Equal("EnemyPhysicalAutoAttack", hit.CalculationPreset);
        Assert.Same(EffectCalculationPresets.EnemyPhysicalAutoAttack, hit.Preset);
        Assert.Empty(hit.Variants);
        Assert.Empty(attack.Applies);
    }

    [Fact]
    public void Barbarous_Lashers_Crush_Armor_Is_A_Cast_Hit_And_An_Armor_Debuff()
    {
        var crush = Slot(128, 609);
        Assert.Equal(2, crush.Priority);
        Assert.Equal(19, crush.DifficultyUnlocked);
        Assert.False(crush.Interruptible);
        Assert.False(crush.CastInterruptible);
        Assert.Equal(SlotTimer.Between(9, 22), crush.InitialCooldown);
        Assert.Equal(SlotTimer.Of(18), crush.Cooldown);
        Assert.Equal(SlotTimer.Of(1.5), crush.Padding);
        Assert.Equal(1, crush.CastTime);
        Assert.Equal(650, crush.Range);
        Assert.True(crush.ChangeTargetOnTaunt);
        var hit = Assert.Single(crush.Hits);
        Assert.Equal(731, hit.EffectId);
        Assert.Equal(8.87, hit.Coefficient);
        Assert.Equal(CreatureAttribute.Strength, hit.Attribute);
        Assert.Equal(DamageSchool.Physical, hit.School);
        Assert.Equal(0.01, hit.Spread);
        Assert.Equal("EnemyPhysicalDirect", hit.CalculationPreset);
        var debuff = Assert.Single(crush.Applies);
        Assert.Equal(730, debuff.Id);
        Assert.Equal(CreatureEffectTags.Debuff, debuff.Tags);
        Assert.Equal(12, debuff.Duration);
        Assert.Equal(new CreatureEffectModifier("Armor", "Multiplicitive", 0.9), Assert.Single(debuff.Modifiers));
    }

    [Fact]
    public void First_Mate_Marrows_Wavestomp_Hits_A_Random_Member_And_Slows()
    {
        var wavestomp = Slot(125, 599);
        Assert.Equal(3, wavestomp.Priority);
        Assert.Equal(SlotTimer.Of(7), wavestomp.InitialCooldown);
        Assert.Equal(SlotTimer.Of(17), wavestomp.Cooldown);
        Assert.Equal(2.5, wavestomp.CastTime);
        Assert.True(wavestomp.Area);
        Assert.Equal(CreatureTargetSelection.RandomActorSet, wavestomp.Target!.Selection);
        Assert.Equal(1, wavestomp.Target.MinTargets);
        Assert.Equal(1, wavestomp.Target.MaxTargets);
        var hit = Assert.Single(wavestomp.Hits);
        Assert.Equal(8.41, hit.Coefficient);
        Assert.Equal(CreatureAttribute.Strength, hit.Attribute);
        Assert.Equal(DamageSchool.Magic, hit.School);
        Assert.Equal("Water", hit.Element);
        Assert.Equal("EnemyMagicalArea", hit.CalculationPreset);
        var slow = Assert.Single(wavestomp.Applies);
        Assert.Equal(719, slow.Id);
        Assert.Equal(6, slow.Duration);
        Assert.Contains(new CreatureEffectModifier("Haste", "Additive", -0.5), slow.Modifiers);
        Assert.True(slow.Tags.HasFlag(CreatureEffectTags.CrowdControl));
    }

    [Fact]
    public void First_Mate_Marrows_Keelhaul_Is_A_Pool_Hit_And_A_Damage_Over_Time()
    {
        var keelhaul = Slot(125, 1763);
        Assert.Equal(9, keelhaul.Priority);
        Assert.Equal(19, keelhaul.DifficultyUnlocked);
        Assert.Equal(15, keelhaul.InitialCooldown.Minimum);
        Assert.Equal(15, keelhaul.InitialCooldown.Maximum);
        Assert.Equal(40, keelhaul.Cooldown.Minimum);
        Assert.Equal(40, keelhaul.Cooldown.Maximum);
        var pool = keelhaul.Hits.Single(h => h.EffectId == 2474);
        Assert.Equal(2.79, pool.Coefficient);
        Assert.Equal(CreatureAttribute.PrimaryAttribute, pool.Attribute);
        Assert.Null(pool.Period);
        var dot = keelhaul.Hits.Single(h => h.EffectId == 2455);
        Assert.Equal(1.12, dot.Coefficient);
        Assert.Equal(CreatureAttribute.PrimaryAttribute, dot.Attribute);
        Assert.Equal(1.5, dot.Period);
        Assert.Equal(24, dot.Duration);
        Assert.Equal(5, dot.MaxStacks);
        Assert.Equal("EnemyMagicalOT", dot.CalculationPreset);
    }

    [Fact]
    public void First_Mate_Marrows_Other_Slots()
    {
        var strike = Slot(125, 592);
        Assert.Equal(SlotTimer.Of(3.5), strike.Cooldown);
        Assert.Equal(0, strike.Priority);
        Assert.Equal(CreatureTargetSelection.Threat, strike.Target!.Selection);
        var tide = Slot(125, 1786);
        Assert.Equal(SlotTimer.Of(40), tide.InitialCooldown);
        Assert.Equal(SlotTimer.Of(70), tide.Cooldown);
        Assert.Equal(10, tide.Priority);
    }

    [Fact]
    public void The_Dungeon_Creatures_Have_738_Slots_Of_682_Abilities()
    {
        var slots = DungeonCreatures.SelectMany(c => c.Abilities).ToList();
        Assert.Equal(195, DungeonCreatures.Count());
        Assert.Equal(738, slots.Count);
        Assert.Equal(682, slots.Select(s => s.AbilityId).Distinct().Count());
        var byActivation = slots.GroupBy(s => s.Activation).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(619, byActivation[CreatureActivation.TimerBased]);
        Assert.Equal(69, byActivation[CreatureActivation.Passive]);
        Assert.Equal(24, byActivation[CreatureActivation.Manual]);
        Assert.Equal(17, byActivation[CreatureActivation.OnDeath]);
        Assert.Equal(5, byActivation[CreatureActivation.OnGameplayEvent]);
        Assert.Equal(3, byActivation[CreatureActivation.ChargeBased]);
        Assert.Equal(1, byActivation[CreatureActivation.Timeline]);
        var unlocked = slots.Where(s => s.DifficultyUnlocked > 0).GroupBy(s => s.DifficultyUnlocked).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(96, unlocked[19]);
        Assert.Equal(1, unlocked[35]);
        Assert.Equal(2, unlocked[41]);
    }

    [Fact]
    public void The_Abilities_Of_The_Dungeon_Creatures_Have_Their_Target_Policies_And_Interrupt_Flags()
    {
        var abilities = DungeonCreatures.SelectMany(c => c.Abilities).GroupBy(s => s.AbilityId).Select(g => g.First()).ToList();
        Assert.Equal(190, abilities.Count(a => a.Target == null));
        Assert.Equal(97, abilities.Count(a => a.CastInterruptible == true));
        Assert.Equal(51, abilities.Count(a => a.ChangeTargetOnTaunt));
        // The threat mode ThreatSortedPreferNonHighestThreat is on one ability of a creature of no dungeon.
        Assert.Equal(0, abilities.Count(a => a.Target?.ThreatMode == CreatureThreatMode.ThreatSortedPreferNonHighestThreat));
        Assert.Equal(1, GameCreatures.All.SelectMany(c => c.Abilities)
            .Where(s => s.Target?.ThreatMode == CreatureThreatMode.ThreatSortedPreferNonHighestThreat).Select(s => s.AbilityId).Distinct().Count());
    }

    [Fact]
    public void Auto_Attacks_Are_At_Priority_0_On_173_Dungeon_Creatures()
    {
        var auto = DungeonCreatures.SelectMany(c => c.Abilities.Select(s => (Creature: c, Slot: s))).Where(x => x.Slot.AutoAttack).ToList();
        Assert.Equal(173, auto.Select(x => x.Creature.Id).Distinct().Count());
        Assert.All(auto, x => Assert.Equal(0, x.Slot.Priority));
        // A creature's auto attack can have a slot in several phases: 181 pairs of a creature and an ability, 188 slots.
        Assert.Equal(188, auto.Count);
        var pairs = auto.GroupBy(x => (x.Creature.Id, x.Slot.AbilityId)).ToList();
        Assert.Equal(181, pairs.Count);
        Assert.Equal(98, pairs.Count(g => g.First().Slot.Cooldown.Kind == SlotTimerKind.Fixed));
        Assert.Equal(83, pairs.Count(g => g.First().Slot.Cooldown.Kind == SlotTimerKind.Range));
    }

    [Fact]
    public void A_Slot_Timer_With_A_Curve_Names_It()
    {
        var calculated = GameCreatures.All.SelectMany(c => c.Abilities).Where(s => s.Cooldown.Kind == SlotTimerKind.Calculation).ToList();
        Assert.Equal(2, calculated.Count);
        Assert.Contains(calculated, s => s.Cooldown.Calculation == "CVC_ST_BossArbiter_TankSlam_Cooldown");
    }

    [Fact]
    public void The_Tanking_Dummy_Has_No_Slot_And_Three_Passive_Abilities()
    {
        var dummy = GameCreatures.ById(4)!;
        Assert.Empty(dummy.Abilities);
        Assert.Equal([6, 518, 519], dummy.PassiveAbilities);
        Assert.Equal(120, dummy.Strength);
    }

    [Fact]
    public void The_Two_Ice_Shardling_Creatures_Are_By_Id_And_Not_By_Name()
    {
        Assert.Equal([152, 161], GameCreatures.Named("Ice Shardling").Select(c => c.Id));
        Assert.Null(GameCreatures.ByName("Ice Shardling"));
        var shardling = GameCreatures.ById(152)!;
        Assert.Equal("Ice Shardling", shardling.Name);
        Assert.Contains(shardling.Abilities, s => s.AutoAttack);
    }

    [Fact]
    public void The_Preset_Flags_Of_The_Enemy_Rows()
    {
        const EffectCalculationFlags everyEnemyHit = EffectCalculationFlags.DifficultyMultipliers | EffectCalculationFlags.IncomingMultipliers;
        const EffectCalculationFlags physical = EffectCalculationFlags.PhysicalDamageReduction | EffectCalculationFlags.PhysicalIncomingDamageMultiplier;
        const EffectCalculationFlags magic = EffectCalculationFlags.MagicDamageReduction | EffectCalculationFlags.MagicalIncomingDamageMultiplier;
        Assert.Equal(EffectCalculationFlags.Miss | EffectCalculationFlags.Dodge | EffectCalculationFlags.Parry | EffectCalculationFlags.Block
            | EffectCalculationFlags.Crit | EffectCalculationFlags.Armor | everyEnemyHit | physical, EffectCalculationPresets.EnemyPhysicalAutoAttack.Flags);
        Assert.Equal(EffectCalculationFlags.Block | EffectCalculationFlags.Armor | everyEnemyHit | physical, EffectCalculationPresets.EnemyPhysicalDirect.Flags);
        Assert.Equal(EffectCalculationFlags.Armor | EffectCalculationFlags.Avoidance | EffectCalculationFlags.AoeMultiplier | everyEnemyHit | physical,
            EffectCalculationPresets.EnemyPhysicalArea.Flags);
        Assert.Equal(everyEnemyHit | physical, EffectCalculationPresets.EnemyPhysicalOT.Flags);
        Assert.Equal(EffectCalculationFlags.Avoidance | EffectCalculationFlags.AoeMultiplier | everyEnemyHit | magic, EffectCalculationPresets.EnemyMagicalArea.Flags);
        Assert.Equal(everyEnemyHit | magic, EffectCalculationPresets.EnemyMagicalOT.Flags);
        Assert.Equal(0.2, EffectCalculationPresets.EnemyMagicalArea.DefaultSpread);
        Assert.Equal("EnemyMagicalArea", EffectCalculationPresets.EnemyMagicalArea.Name);
    }

    /// <summary>
    /// The flags an enemy's hit reads (<see cref="CreatureAbilityHit.TargetFlags"/>): the preset's, with no school pair for a
    /// hit of no school. High Tide's effect 716 is Magic by its tag with preset EnemyPhysicalArea.
    /// </summary>
    [Fact]
    public void A_Hits_Target_Flags_Are_Its_Presets_With_No_Pair_For_No_School()
    {
        var pairs = EffectCalculationFlags.PhysicalDamageReduction | EffectCalculationFlags.PhysicalIncomingDamageMultiplier
            | EffectCalculationFlags.MagicDamageReduction | EffectCalculationFlags.MagicalIncomingDamageMultiplier;
        var tide = new CreatureAbilityHit { EffectId = 716, School = DamageSchool.Magic, CalculationPreset = "EnemyPhysicalArea" };
        Assert.Equal(EffectCalculationPresets.EnemyPhysicalArea.Flags, tide.TargetFlags);
        var none = tide with { School = null };
        Assert.Equal(EffectCalculationPresets.EnemyPhysicalArea.Flags & ~pairs, none.TargetFlags);
        var tideHit = FirstMateMarrowGameCreature.Abilities.SelectMany(s => s.Hits).First(h => h.EffectId == 716);
        Assert.Equal(DamageSchool.Magic, tideHit.School);
    }

    [Fact]
    public void The_Preset_Table_Has_Every_Row_Of_The_Game_Data()
    {
        Assert.Equal(27, EffectCalculationPresets.All.Count);
        Assert.Equal(EffectCalculationFlags.None, EffectCalculationPresets.Empty.Flags);
        Assert.Equal(EffectCalculationFlags.None, EffectCalculationPresets.FlatTrue.Flags);
        Assert.Equal(0, EffectCalculationPresets.FlatTrue.DefaultSpread);
        Assert.Same(EffectCalculationPresets.HeroPhysicalDirectNoBlock, EffectCalculationPresets.ByName("HeroPhysicalDirect_NoBlock"));
        Assert.Null(EffectCalculationPresets.ByName("NoSuchRow"));
        // Every hit of every creature names a row of the table.
        var names = GameCreatures.All.SelectMany(c => c.Abilities).SelectMany(s => s.Hits).Select(h => h.CalculationPreset).Where(n => n != null).Distinct();
        Assert.All(names, n => Assert.NotNull(EffectCalculationPresets.ByName(n!)));
    }

    [Fact]
    public void Enemy_Hits_Take_The_Difficulty_Multipliers_And_The_Presets_Without_Them_Are_Known()
    {
        var hits = GameCreatures.All.SelectMany(c => c.Abilities).SelectMany(s => s.Hits).Where(h => h.Preset != null).ToList();
        var without = hits.Where(h => !h.Preset!.Flags.HasFlag(EffectCalculationFlags.DifficultyMultipliers)).Select(h => h.CalculationPreset).Distinct().Order().ToList();
        Assert.Equal(["Empty", "FlatMagicalTargetScaling", "FlatTrue", "HeroMagicalArea", "HeroMagicalDirect", "HeroMagicalOT"], without);
    }

    [Fact]
    public void The_Damage_Scale_Is_The_Game_Datas_At_1_And_21_To_52()
    {
        Assert.Equal(1.31, DifficultyScaling.WithDifficulty(1)!.Damage);
        Assert.Equal(32.5, DifficultyScaling.WithDifficulty(21)!.Damage);
        Assert.Equal(175.45, DifficultyScaling.WithDifficulty(47)!.Damage);
        Assert.Equal(226.36, DifficultyScaling.WithDifficulty(47)!.Health);
        Assert.Equal(242.65, DifficultyScaling.WithDifficulty(52)!.Damage);
        Assert.Equal(33, DifficultyScaling.Levels.Count);
        // The game data has no difficulty from 2 to 20.
        Assert.Null(DifficultyScaling.WithDifficulty(2));
        Assert.Null(DifficultyScaling.WithDifficulty(20));
        Assert.Equal(2.97 * 120 * 175.45, 2.97 * GameCreatures.ById(128)!.Strength * DifficultyScaling.WithDifficulty(47)!.Damage);
    }

    [Fact]
    public void The_Generated_Difficulty_Levels_Are_The_Hand_Written_Levels_Of_Before()
    {
        (int Eternal, int Difficulty, string Label, double Health, double Damage)[] before =
        [
            (0, 1, "Base", 1.31, 1.31),
            (1, 21, "Eternal 1", 32.5, 32.5),
            (2, 22, "Eternal 2", 34.68, 34.68),
            (3, 23, "Eternal 3", 37, 37),
            (4, 24, "Eternal 4", 39.48, 39.48),
            (5, 25, "Eternal 5", 42.13, 42.13),
            (6, 26, "Eternal 6", 44.95, 44.95),
            (7, 27, "Eternal 7", 47.96, 47.96),
            (8, 28, "Eternal 8", 51.17, 51.17),
            (9, 29, "Eternal 9", 54.6, 54.6),
            (10, 30, "Eternal 10", 58.26, 58.26),
            (11, 31, "Eternal 11", 62.16, 62.16),
            (12, 32, "Eternal 12", 66.33, 66.33),
            (13, 33, "Eternal 13", 70.77, 70.77),
            (14, 34, "Eternal 14", 75.51, 75.51),
            (15, 35, "Eternal 15", 80.57, 80.57),
            (16, 36, "Eternal 16", 85.97, 85.97),
            (17, 37, "Eternal 17", 93.88, 91.73),
            (18, 38, "Eternal 18", 102.52, 97.88),
            (19, 39, "Eternal 19", 111.95, 104.43),
            (20, 40, "Eternal 20", 122.25, 111.43),
            (21, 41, "Eternal 21", 133.49, 118.9),
            (22, 42, "Eternal 22", 145.78, 126.86),
            (23, 43, "Eternal 23", 159.19, 135.36),
            (24, 44, "Eternal 24", 173.83, 144.43),
            (25, 45, "Eternal 25", 189.82, 154.11),
            (26, 46, "Eternal 26", 207.29, 164.43),
            (27, 47, "Eternal 27", 226.36, 175.45),
            (28, 48, "Eternal 28", 247.18, 187.21),
            (29, 49, "Eternal 29", 269.93, 199.75),
            (30, 50, "Eternal 30", 294.76, 213.13),
            (31, 51, "Eternal 31", 321.88, 227.41),
            (32, 52, "Eternal 32", 351.49, 242.65),
        ];
        Assert.Equal(before, DifficultyScaling.Levels.Select(l => (l.Eternal, l.Difficulty, l.Label, l.Health, l.Damage)));
    }

    [Fact]
    public void The_Threat_And_AI_Settings_Are_Constants()
    {
        Assert.Equal(0.1, ThreatSettings.ThreatRelevancyPercentage);
        Assert.Equal(0.1, ThreatSettings.ThreatSurpassPercentageMelee);
        Assert.Equal(0.3, ThreatSettings.ThreatSurpassPercentageRange);
        Assert.False(ThreatSettings.ThreatSurpassEnabledForTanks);
        Assert.Equal(700, ThreatSettings.AggroMeleeRange);
        Assert.Equal(3, ThreatSettings.InitiationThreatMultiplier);
        Assert.Equal(1, ThreatSettings.ForcedTargetExtraThreatBuffer);
        Assert.Equal(0.5, ThreatSettings.ThreatDecayTickTime);
        Assert.Equal(0.97, ThreatSettings.ThreatDecayMultiplierPerTick);
        Assert.Equal(2000, ThreatSettings.HealThreatRange);
        Assert.Equal(5000, ThreatSettings.SecondaryThreatMaxDistance);
        Assert.Equal(0.5, ThreatSettings.NonTankThreatGenerationScaler);
        Assert.Equal(9, AiGlobals.DefaultCCCooldown);
        Assert.Equal(2, AiGlobals.CCAbilityPadding);
        Assert.Equal(2, AiGlobals.InterruptAbilityPadding);
        Assert.Equal(4, AiGlobals.DefaultAILockoutDurationForCCInterrupts);
    }

    [Fact]
    public void The_Party_Scaling_And_Dungeon_Modifier_Rows_Are_Constants()
    {
        Assert.Equal(1.4, PartyScaling.HealthScale4p);
        Assert.Equal(1.8, PartyScaling.HealthScale5p);
        Assert.Equal(1.2, PartyScaling.EnemyHealthModifierLevel0Multiplier);
        Assert.Equal(0.65, PartyScaling.EnemyHealthModifierLevel4Multiplier);
        Assert.Equal(1.65, PartyScaling.PlayerDamageModifierLevel4Multiplier);
        Assert.Equal(0.5, PartyScaling.NoTankBonusPlayerIncomingPhysicalDamageMultiplierMultAtMaxDungeonDifficulty);
        Assert.Equal(1.7, PartyScaling.NoTankBonusPlayerIncomingAreaOfEffectDamagenMultiplierMultAtMaxDungeonDifficulty);
        Assert.Equal(1.1, DungeonModifierScales.ChallengeEnemyBoostHealthScaler);
        Assert.Equal(1.1, DungeonModifierScales.ChallengeEnemyBoostDamageScaler);
        Assert.Equal(1.05, DungeonModifierScales.UltimatumBossBoostDamageScaler);
        Assert.Equal(1.5, DungeonModifierScales.EmpoweredMinionsEnemyBuffOutgoingDamageScale);
        Assert.Equal(1728, DungeonModifierScales.StormShieldBaseDamage);
        Assert.Equal(650, DungeonModifierScales.MeteorRainMeteorFlatDamage);
        Assert.Equal(2000, DungeonModifierScales.AnomalousOrbsOrbDetonateDamage);
        Assert.Equal(19, DungeonModifierScales.AbilityUnlockLevel);
        Assert.Equal(35, DungeonModifierScales.AbilityUnlockPinnacleHard);
        Assert.Equal(41, DungeonModifierScales.AbilityUnlockPinnacleUltimate);
    }
}
