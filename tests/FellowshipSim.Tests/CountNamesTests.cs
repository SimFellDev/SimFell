using FellowshipSim.Core.APL;
using FellowshipSim.Core.Overrides;
using FellowshipSim.Engine;

namespace FellowshipSim.Tests;

public class CountNamesTests
{
    private const string Counts = """
        ability.apocalypse.damage_damage_scaling_target_count_threshold
        ability.arachnid_assault.num_targets_damage_falloff_threshold
        ability.blinding_slash.blinded_max_stacks
        ability.blinding_slash.damage_scaling_target_count_threshold
        ability.blood_arc.damage_scaling_target_count_threshold
        ability.bloodbound_spirit.damage_scaling_target_count_threshold
        ability.bloodbound_spirit.pulses
        ability.bursting_ice.damage_scaling_target_count_threshold
        ability.celestial_shot.impetus_mark_stacks
        ability.celestial_shot.impetus_max_stacks
        ability.chain_lightning.max_num_of_targets
        ability.chronoshift.damage_target_count_threshold
        ability.cold_snap.orb_gain
        ability.detonate.num_hits_per_target
        ability.double_strike.hits
        ability.earthfist_barrage.punches
        ability.echoes_of_ruin.targets
        ability.fated_strike.cleave_damage_falloff_target_count_threshold
        ability.fire_ball.damage_scaling_target_count_threshold
        ability.fire_frogs.base_attacks_per_frog
        ability.fire_frogs.fire_frog_ability_num_frogs
        ability.flight_of_the_navir.swallow_count
        ability.fluttercall_jubilee.num_of_turrets
        ability.fluttercall_restore_life.pink_flutterflies_beckoned
        ability.focused_wrath.max_stacks_limit
        ability.focused_wrath.num_of_stacks
        ability.glacial_blast.glacial_assault_explosion_max_targets
        ability.granddesign.targets
        ability.grim_carve.damage_scaling_target_count_threshold
        ability.grim_carve.spins
        ability.hammer_storm.lightning_target_threshold_for_damage_scale
        ability.hammer_storm.max_spins
        ability.hammer_storm.target_threshold_for_damage_scale
        ability.heart_bloom.amount_of_boomshrooms
        ability.highwind_arrow.base_ricochets
        ability.hold_the_line.empowered_max_stacks
        ability.ice_comet.target_count_threshold
        ability.icicles_of_anzhyr.aoe_number_of_volleys
        ability.incinerate.stack_limit
        ability.incinerate.target_count_damage_scaling_threshold
        ability.lashing_stormkick.target_threshold_for_damage_scale
        ability.leap_smash.target_threshold_for_damage_scale
        ability.life_petal.boomshrooms
        ability.luminous_barrier.baseline_charge_count
        ability.lunarlight_mark.extra_targets
        ability.lunarlight_mark.max_stacks
        ability.lunarlight_mark.stacks_applied
        ability.lunarlight_salvo.aoe_target_count_threshold
        ability.matriarch_macabre.clones
        ability.measured_strike.damage_scaling_target_count_threshold
        ability.multishot.empowered_minimum_arrows
        ability.multishot.target_count_threshold
        ability.natures_fury.hits
        ability.omega_reprieval.buff_max_stacks
        ability.omega_reprieval.stacks
        ability.omnistrike.damage_scaling_target_count_threshold
        ability.omnistrike.max_targets
        ability.owed_in_blood.max_stacks
        ability.prickly_vine.boomshrooms
        ability.pyromania.max_num_spreads
        ability.radiant_blast.target_count_threshold
        ability.raging_tempest.aoe_impact_target_threshold_for_damage_scale
        ability.raging_tempest.max_stacks
        ability.reavers_edge.damage_scaling_target_count_threshold
        ability.rising_earth.earthfall_charges
        ability.rising_storm.stormfall_charges
        ability.ruptured_dawn.damage_scaling_target_count_threshold
        ability.sahrils_wrath.buff_max_stacks
        ability.sahrils_wrath.damage_damage_falloff_target_count_threshold
        ability.serenity.heal_max_stacks
        ability.shatter_earth.target_count_damage_scaling_threshold
        ability.shield_slam.reduced_incoming_damage_from_target_max_stack_count
        ability.shield_slam.target_count_threshold
        ability.shield_throw.max_num_bounces
        ability.shining_halo.damage_scaling_target_count_threshold
        ability.shockwave.max_targets
        ability.shockwave.target_count_threshold
        ability.shroomsplosion.target_count_damage_scaling_threshold
        ability.siblingofwind.strikes
        ability.skittering_blades.num_targets_damage_falloff_threshold
        ability.sky_crash.aoe_damage_scaling_target_count_threshold
        ability.skystriders_supremacy.max_stacks
        ability.solar_blades.damage_scaling_target_count_threshold
        ability.soulbrand.buff_active_additional_direct_damage_number_of_ticks
        ability.spirited_vortex.target_count_damage_scaling_threshold
        ability.starfall_volley.target_count_threshold
        ability.stone_shield.hits
        ability.stone_shield.max_num_stones
        ability.stone_shield.target_count_threshold
        ability.sun_strike.cleave_target_count_threshold
        ability.sun_strike.sunstruck_max_stacks
        ability.sweeping_strike.damage_damage_scaling_target_count_threshold
        ability.twilight_skybolt.casts_per_eclipse_cycle
        ability.twilight_skybolt.power_charge_max_charges
        ability.volatile_poison.base_ticks
        ability.wild_swing.target_threshold_for_damage_scale
        ability.wind_kick.target_threshold_for_damage_scale
        aspect.diamond_strike.amplify_max_stacks
        gem.harmonious_soul.max_stacks
        gem.harmonious_soul_ii.max_stacks
        glyph.the_vehement.target_count_scaling
        hero.aeona.clairvoyance_max_stacks
        hero.deferredfate.buckets
        hero.elarion.refund_mark_stacks
        hero.elarion.refund_nearby_enemies
        hero.elarion.refund_nearby_mark_stacks
        hero.gunde.feathers_per_spirit_refund
        hero.gunde.max_feathers_alive
        hero.rime.max_winter_orbs
        hero.rime.swallows_per_winter_orb
        hero.sylvie.max_resources_tertiary
        hero.xavian.max_resources
        hero.xavian.solaris_target_threshold
        legendary.bleeding_hearts.charges_num_of_charges
        legendary.bloody_mess.additional_ticks_amount
        legendary.carrion_onslaught.dot_transfer_talent_instant_aoe_with_buff_damage_and_orbs_orbs_per_period
        legendary.carrion_onslaught.dot_transfer_talent_instant_aoe_with_buff_damage_and_orbs_stacks_per_orb
        legendary.carrion_onslaught.instant_aoe_with_buff_damage_and_orbs_new_max_stack_limit
        legendary.everlasting_spirit.target_count_damage_scaling_threshold
        legendary.executioners_grin.max_stacks
        legendary.explosivo.casted_placed_aoe_talent_added_charges_max_charges
        legendary.fire_toad.bonus_fire_toad_num_toads
        legendary.fire_toad.fire_toad_target_count_damage_scaling_threshold
        legendary.frostwyrms_spite.stack_buff_for_instant_single_damage_max_num_stacks
        legendary.frostwyrms_spite.stack_buff_for_instant_single_damage_target_count_threshold
        legendary.grossly_incandescent.number_of_stacks
        legendary.harmonizing_refractions.max_stacks
        legendary.iron_sentinel.charges_num_charges
        legendary.mass_entropy.charged_max_charges
        legendary.razor_crash.extra_targets
        legendary.resplendent_dawn.max_stacks
        legendary.shimmer.increased_incoming_damage_debuff_max_stacks
        legendary.thundering_vortex.buff_max_stacks
        legendary.thundering_vortex.stacks_consumed
        legendary.undulating_spirit.stacks_granted
        legendary.unrelenting_thicket.max_charges
        legendary.unrelenting_thicket.number_turrets_spawned
        relic.accursed_trophy.max_stacks
        sigil.hidden_power.stacks_needed
        sigil.hunters_focus.max_stacks
        sigil.seized_opportunity.crits_needed
        talent.ace_of_spades.charged_max_charges
        talent.agonizing_blaze.max_stacks
        talent.apocalyptic_surge.max_stacks
        talent.apocalyptic_surge.stacks_granted
        talent.avalanche.comets_from_striking_trice
        talent.avalanche.comets_from_striking_twice
        talent.bloodcraze.pulses
        talent.bloodcraze.target_threshold_scaling
        talent.bloomin_boomshrooms.ally_target_heal_max_num_of_minions_to_ally
        talent.cascading_inferno.max_stacks
        talent.cascading_inferno.stacks_threshold
        talent.chrona_tap.spenders_to_mana_regen_max_stacks
        talent.coalescing_frost.channeled_beam_single_damage_talent_delayed_aoe_target_count_threshold
        talent.coalescing_frost.crit_double_stack_amount
        talent.continuum_shift.casted_projectile_damage_increase_debuff_talent_damage_ability_buff_instant_single_target_damage_and_dot_max_targets
        talent.deadly_scheme.max_stack
        talent.deep_rend.increased_drop_amount_new_amount
        talent.divine_light.buff_max_stacks
        talent.divine_light.stacks_at_proc
        talent.edge_of_ruin.instant_self_buff_detonate_all_active_dots_target_count_damage_threshold
        talent.entropic_burst.dot_aoe_aoe_target_count_damage_threshold
        talent.entropic_burst.max_stacks
        talent.far_beyond_driven.talent_auto_attack_buff_durational_stat_bonus_max_stacks
        talent.feed_the_queen.heavy_attack_spender_damage_increase_max_stacks
        talent.fervent_supremacy.self_buff_for_aoe_projectile_max_stacks
        talent.final_crescendo.casted_projectile_heavy_damage_talent_stacks_more_damage_and_bounces_max_bounces
        talent.final_crescendo.stacks_more_damage_and_bounces_max_stacks
        talent.flare_up.target_count_threshhold
        talent.flower_power.charges_max_charges
        talent.focused_expanse.max_charges
        talent.forbidden_technique.damage_builder_max_stack_count
        talent.forbidden_technique.melee_damage_immediate_self_buff_talent_damage_builder_target_count_threshold
        talent.frog_squad.extra_attacks
        talent.frog_squad.fire_frog_ability_talent_extra_frogs_num_extra_frogs
        talent.frostweavers_wrath.max_stacks
        talent.glacial_assault.instant_and_bonus_damage_max_stacks
        talent.gleaming_shield.max_stacks
        talent.gleaming_strikes.extra_debuff_from_crit_extra_debuff_stack
        talent.golden_hour.omega_stacks
        talent.gushing_blood.additional_max_targets
        talent.hallowed_shield.parry_boost_stack_cap
        talent.harrowing_ice.casted_debuff_aoe_damage_talent_stacking_damage_bonus_max_stacks
        talent.harsh_winds.max_stacks
        talent.hemotoxin.max_stacks
        talent.hemotoxin.target_scaling_threshold
        talent.icy_flow.max_stacks
        talent.in_bloom.increased_early_pulses_number_of_pulses
        talent.invictus.secondary_stat_boosts_crit_chance_crit_chance_to_damage_on_commit_target_count_threshold
        talent.kill_em_all.always_hit_window_buff_buff_max_stacks
        talent.lights_oath.cost
        talent.lights_oath.proc_stack_cap
        talent.malevolence.talent_damage_spenders_buff_other_spender_max_number_of_stacks
        talent.massacre.stacks_to_haste_max_stacks
        talent.murder_of_crows.stacks
        talent.navirs_keeper.buff_stacks
        talent.oathshatter.target_threshold_scaling
        talent.paradoxical_twist.empowered_cleave_max_additional_targets
        talent.punishing_strikes.max_stacks
        talent.punishing_strikes.stacks_at_proc
        talent.quickening.max_procs
        talent.quickening.procs_per_hit
        talent.ravens_precision.dot_transfer_talent_explosion_on_pickup_target_threshold_scaling
        talent.reign_of_fire.max_stacks
        talent.resonant_fate.stacks_to_consume
        talent.resurgent_winds.max_stacks
        talent.sacred_barrier.single_target_absorb_talent_single_target_absorb_charges_max_charges
        talent.schism.max_stacks
        talent.seething_burst.aoe_damage_num_targets_damage_falloff_threshold
        talent.shattering_obelisk.incoming_damage_to_damage_target_count_damage_scaling_threshold
        talent.shattering_obelisk.max_pulses
        talent.sledgehammer.target_threshold_for_damage_scale
        talent.sprouting_nettles.additional_projectiles
        talent.square_hammer.stacking_buff_consumed_by_next_spender_stacker_max_stacks
        talent.strikers_aim.max_stacks
        talent.suns_verdict.single_target_filler_melee_talent_aoe_proc_buff_aoe_damage_scaling_target_count_threshold
        talent.suns_verdict.stack_cap
        talent.synchronized_fluttering.casted_multi_max_targets
        talent.thunderstruck.extra_bounces
        talent.uchronia.resource_to_free_spender_resource_threshold
        talent.vanguard_of_vengeance.buff_stack_cap
        talent.warden_of_the_temple.consumed_buffs_to_defensive_buff_max_stacks_for_activation
        talent.warden_of_the_temple.num_of_stacks
        talent.whipping_apex.instant_self_defensive_max_stacks
        """;

    private static string LineOf(TunedValue value) =>
        $"{EngineOverrideLine.KindWords(value.Kind).Replace(' ', '_')}.{AplNames.Slug(value.RecordName ?? value.Record.Name)}.{value.Slug}";

    [Fact]
    public void The_Values_That_Take_A_Whole_Number_Are_These_Counts() =>
        Assert.Equal(Counts.ReplaceLineEndings("\n").Split('\n'), OverrideValues.All.Where(value => value.IsWhole).Select(LineOf).Order(StringComparer.Ordinal));

    [Theory]
    [InlineData("MaxStacks", true)]
    [InlineData("StacksAtProc", true)]
    [InlineData("StackBuffForInstantSingleDamageMaxNumStacks", true)]
    [InlineData("StackBuffForInstantSingleDamageBuffDuration", false)]
    [InlineData("AoeDamageNumTargetsDamageFalloffThreshold", true)]
    [InlineData("TargetThresholdForDamageScale", true)]
    [InlineData("HealthThreshold", false)]
    [InlineData("BaseAttacksPerFrog", true)]
    [InlineData("ResourcePerStack", false)]
    [InlineData("ResourceGainPerHit", false)]
    [InlineData("ProcsPerHit", true)]
    [InlineData("SigilProcsPerMinute", false)]
    [InlineData("DamageCooldownResetPPM", false)]
    [InlineData("TimeBetweenTargets", false)]
    [InlineData("MaxRadiusFromTarget", false)]
    [InlineData("SigilMaxRank", true)]
    [InlineData("AbilityDuration", false)]
    public void The_Last_Word_But_For_Its_Qualifiers_Decides(string name, bool isCount) => Assert.Equal(isCount, CountNames.IsCount("Sample", name));

    [Theory]
    [InlineData("Xavian", "HeroMaxResources", true)]
    [InlineData("Tariq", "HeroMaxResources", false)]
    [InlineData("ColdSnap", "OrbGain", true)]
    public void A_Count_Of_One_Record_Alone_Is_Listed_With_Its_Record(string record, string name, bool isCount) =>
        Assert.Equal(isCount, CountNames.IsCount(record, name));

    [Fact]
    public void Every_Other_Value_Takes_A_Fraction() =>
        Assert.All(OverrideValues.All.Where(value => !value.IsWhole), value => Assert.True(value.InRange(Math.Abs(value.Defaults[0]) + 0.5) && value.Most == null));
}
