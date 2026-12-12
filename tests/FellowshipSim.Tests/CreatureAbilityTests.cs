using FellowshipSim.Core.Domain;
using FellowshipSim.Core.Dungeons;

namespace FellowshipSim.Tests;

public class CreatureAbilityTests
{
    private static CreatureAbilitySlot Slot(int creature, int ability) =>
        GameCreatures.ById(creature)!.Abilities.Single(s => s.AbilityId == ability);

    private static IEnumerable<CodexCreature> DungeonCreatures => GameCreatures.All.Where(c => c.FoundIn.Count > 0);

    private readonly record struct CreatureSlot(CodexCreature Creature, CreatureAbilitySlot Slot);

    private readonly record struct CreatureAbilityKey(int CreatureId, int AbilityId);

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
        Assert.Equal(7, crush.DifficultyUnlocked);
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
        Assert.Equal(7, keelhaul.DifficultyUnlocked);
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
    public void The_Dungeon_Creatures_Have_737_Slots_Of_681_Abilities()
    {
        var slots = DungeonCreatures.SelectMany(c => c.Abilities).ToList();
        Assert.Equal(195, DungeonCreatures.Count());
        Assert.Equal(737, slots.Count);
        Assert.Equal(681, slots.Select(s => s.AbilityId).Distinct().Count());
        var byActivation = slots.GroupBy(s => s.Activation).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(618, byActivation[CreatureActivation.TimerBased]);
        Assert.Equal(69, byActivation[CreatureActivation.Passive]);
        Assert.Equal(24, byActivation[CreatureActivation.Manual]);
        Assert.Equal(17, byActivation[CreatureActivation.OnDeath]);
        Assert.Equal(5, byActivation[CreatureActivation.OnGameplayEvent]);
        Assert.Equal(3, byActivation[CreatureActivation.ChargeBased]);
        Assert.Equal(1, byActivation[CreatureActivation.Timeline]);
        var unlocked = slots.Where(s => s.DifficultyUnlocked > 0).GroupBy(s => s.DifficultyUnlocked).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(96, unlocked[7]);
        Assert.Single(unlocked);
        var pinnacle = slots.Where(s => s.RequiredPinnacleTier != null).GroupBy(s => s.RequiredPinnacleTier!).ToDictionary(g => g.Key, g => g.Count());
        Assert.Equal(1, pinnacle["Hard"]);
        Assert.Equal(2, pinnacle["Nightmare"]);
        Assert.Equal(2, pinnacle.Count);
    }

    [Fact]
    public void Vein_Seeds_And_Blood_Orbs_Require_A_Pinnacle_Tier()
    {
        var veinSeeds = Slot(319, 2032);
        Assert.Equal("Vein Seeds", veinSeeds.AbilityName);
        Assert.Equal("Hard", veinSeeds.RequiredPinnacleTier);
        Assert.Equal(0, veinSeeds.DifficultyUnlocked);
        var bloodOrbs = GameCreatures.ById(321)!.Abilities.Where(s => s.AbilityId == 2304).ToList();
        Assert.Equal(["Default Combat", "Final Phase"], bloodOrbs.Select(s => s.PhaseName).Order());
        Assert.All(bloodOrbs, s => Assert.Equal("Nightmare", s.RequiredPinnacleTier));
        Assert.All(bloodOrbs, s => Assert.Equal(0, s.DifficultyUnlocked));
        Assert.Null(Slot(128, 609).RequiredPinnacleTier);
    }

    [Fact]
    public void The_Abilities_Of_The_Dungeon_Creatures_Have_Their_Target_Policies_And_Interrupt_Flags()
    {
        var abilities = DungeonCreatures.SelectMany(c => c.Abilities).GroupBy(s => s.AbilityId).Select(g => g.First()).ToList();
        Assert.Equal(189, abilities.Count(a => a.Target == null));
        Assert.Equal(99, abilities.Count(a => a.CastInterruptible == true));
        Assert.Equal(52, abilities.Count(a => a.ChangeTargetOnTaunt));
        Assert.Equal(0, abilities.Count(a => a.Target?.ThreatMode == CreatureThreatMode.ThreatSortedPreferNonHighestThreat));
        Assert.Equal(1, GameCreatures.All.SelectMany(c => c.Abilities)
            .Where(s => s.Target?.ThreatMode == CreatureThreatMode.ThreatSortedPreferNonHighestThreat).Select(s => s.AbilityId).Distinct().Count());
    }

    [Fact]
    public void Auto_Attacks_Are_At_Priority_0_On_173_Dungeon_Creatures()
    {
        var auto = DungeonCreatures.SelectMany(c => c.Abilities.Select(s => new CreatureSlot(c, s))).Where(x => x.Slot.AutoAttack).ToList();
        Assert.Equal(173, auto.Select(x => x.Creature.Id).Distinct().Count());
        Assert.All(auto, x => Assert.Equal(0, x.Slot.Priority));
        Assert.Equal(188, auto.Count);
        var pairs = auto.GroupBy(x => new CreatureAbilityKey(x.Creature.Id, x.Slot.AbilityId)).ToList();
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
        Assert.Equal(28, EffectCalculationPresets.All.Count);
        Assert.Equal(EffectCalculationPresets.HeroPhysicalDirect.Flags & ~EffectCalculationFlags.Crit, EffectCalculationPresets.HeroPhysicalDirectNoCrit.Flags);
        Assert.Equal(EffectCalculationFlags.None, EffectCalculationPresets.Empty.Flags);
        Assert.Equal(EffectCalculationFlags.None, EffectCalculationPresets.FlatTrue.Flags);
        Assert.Equal(0, EffectCalculationPresets.FlatTrue.DefaultSpread);
        Assert.Same(EffectCalculationPresets.HeroPhysicalDirectNoBlock, EffectCalculationPresets.ByName("HeroPhysicalDirect_NoBlock"));
        Assert.Null(EffectCalculationPresets.ByName("NoSuchRow"));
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
    public void The_Damage_Scale_Is_The_Game_Datas_At_1_To_50()
    {
        Assert.Equal(2.6, DifficultyScaling.WithDifficulty(1)!.Damage);
        Assert.Equal(77.24, DifficultyScaling.WithDifficulty(21)!.Damage);
        Assert.Equal(266.94, DifficultyScaling.WithDifficulty(47)!.Damage);
        Assert.Equal(394.28787, DifficultyScaling.WithDifficulty(47)!.Health);
        Assert.Equal(308, DifficultyScaling.WithDifficulty(50)!.Damage);
        Assert.Equal(50, DifficultyScaling.Levels.Count);
        Assert.Null(DifficultyScaling.WithDifficulty(0));
        Assert.Null(DifficultyScaling.WithDifficulty(51));
        Assert.Equal(2.97 * 120 * 266.94, 2.97 * GameCreatures.ById(128)!.Strength * DifficultyScaling.WithDifficulty(47)!.Damage);
    }

    [Fact]
    public void The_Difficulty_Levels_Are_Eternal_1_To_50_With_The_Game_Datas_Scales()
    {
        DifficultyLevel[] levels =
        [
            new(1, 1, "Eternal 1", 2.6, 2.6),
            new(2, 2, "Eternal 2", 4.66, 4.66),
            new(3, 3, "Eternal 3", 10.49, 10.49),
            new(4, 4, "Eternal 4", 14.47, 14.47),
            new(5, 5, "Eternal 5", 22.98, 22.98),
            new(6, 6, "Eternal 6", 37.37, 37.37),
            new(7, 7, "Eternal 7", 39.61, 39.61),
            new(8, 8, "Eternal 8", 41.952232, 41.55),
            new(9, 9, "Eternal 9", 44.432964, 43.57),
            new(10, 10, "Eternal 10", 47.060387, 45.7),
            new(11, 11, "Eternal 11", 49.843174, 47.94),
            new(12, 12, "Eternal 12", 52.790516, 50.28),
            new(13, 13, "Eternal 13", 55.91214, 52.73),
            new(14, 14, "Eternal 14", 59.218353, 55.31),
            new(15, 15, "Eternal 15", 62.720074, 58.01),
            new(16, 16, "Eternal 16", 66.428856, 60.85),
            new(17, 17, "Eternal 17", 70.35695, 63.82),
            new(18, 18, "Eternal 18", 74.51731, 66.94),
            new(19, 19, "Eternal 19", 78.9237, 70.21),
            new(20, 20, "Eternal 20", 83.59064, 73.64),
            new(21, 21, "Eternal 21", 88.53354, 77.24),
            new(22, 22, "Eternal 22", 93.76874, 81.01),
            new(23, 23, "Eternal 23", 99.31349, 84.97),
            new(24, 24, "Eternal 24", 105.186134, 89.12),
            new(25, 25, "Eternal 25", 111.40603, 93.47),
            new(26, 26, "Eternal 26", 117.99372, 98.04),
            new(27, 27, "Eternal 27", 124.97096, 102.83),
            new(28, 28, "Eternal 28", 132.36078, 107.85),
            new(29, 29, "Eternal 29", 140.18758, 113.12),
            new(30, 30, "Eternal 30", 148.4772, 118.65),
            new(31, 31, "Eternal 31", 157.257, 124.44),
            new(32, 32, "Eternal 32", 166.55597, 130.52),
            new(33, 33, "Eternal 33", 176.4048, 136.9),
            new(34, 34, "Eternal 34", 186.83603, 143.59),
            new(35, 35, "Eternal 35", 197.88406, 150.6),
            new(36, 36, "Eternal 36", 209.5854, 157.96),
            new(37, 37, "Eternal 37", 221.97868, 165.68),
            new(38, 38, "Eternal 38", 235.10478, 173.77),
            new(39, 39, "Eternal 39", 249.00708, 182.26),
            new(40, 40, "Eternal 40", 263.73145, 191.16),
            new(41, 41, "Eternal 41", 279.32648, 200.5),
            new(42, 42, "Eternal 42", 295.84372, 210.3),
            new(43, 43, "Eternal 43", 313.33762, 220.57),
            new(44, 44, "Eternal 44", 331.866, 231.35),
            new(45, 45, "Eternal 45", 351.49, 242.65),
            new(46, 46, "Eternal 46", 372.2744, 254.5),
            new(47, 47, "Eternal 47", 394.28787, 266.94),
            new(48, 48, "Eternal 48", 417.603, 279.98),
            new(49, 49, "Eternal 49", 442.29684, 293.66),
            new(50, 50, "Eternal 50", 468.45087, 308),
        ];
        Assert.Equal(levels, DifficultyScaling.Levels);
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
        Assert.Equal(7, DungeonModifierScales.AbilityUnlockLevel);
    }
}
