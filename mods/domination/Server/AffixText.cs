using System;
using System.Collections.Generic;

// Generated from the game data (Mods.dat and Metadata/StatDescriptions/stat_descriptions.txt +
// monster_stat_descriptions.txt, Traditional Chinese / zh-Hant) for the 115 monster affixes
// Domination can inherit. Embedded here because the server-side client.db only carries the
// English blocks; the wording and names match what the zh-Hant client shows in game.
internal static class AffixText
{
    public const string Language = "zh-Hant";

    /// <summary>Monster affix row id to its localized display name (Mods.dat Name).</summary>
    public static readonly IReadOnlyDictionary<string, string> ModNames = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["MonsterModUberMapShaperTouched"] = "瓦爾多的",
        ["MonsterModOverwhelmPDR"] = "破碎的",
        ["MonsterModExtraFireDamage"] = "烈焰之",
        ["MonsterModExtraColdDamage"] = "霧淞之",
        ["MonsterModExtraLightningDamage"] = "電能之",
        ["MonsterModExtraChaosDamage"] = "虛空之",
        ["MonsterModExtraElementalDamage"] = "平衡之",
        ["MonsterModPhysicalDamageReduction"] = "裝甲化的",
        ["MonsterModResistantToFire"] = "岩漿之",
        ["MonsterModResistantToCold"] = "冰之",
        ["MonsterModResistantToLightning"] = "暴風雨之",
        ["MonsterModResistantToChaos"] = "流亡之",
        ["MonsterModIncreasedEvasionRating"] = "模糊的",
        ["MonsterModFasterStartOfEnergyShield"] = "燦爛的",
        ["MonsterModIncreasedLife"] = "豐饒的",
        ["MonsterModIncreasedAccuracy"] = "神射手之",
        ["MonsterModIncreasedCriticalStrikeChance"] = "手術之",
        ["MonsterModLifeRegeneration"] = "九頭蛇之",
        ["MonsterModApplyIgnite"] = "點燃之",
        ["MonsterModApplyShock"] = "導電之",
        ["MonsterModApplyPoison"] = "猛毒之",
        ["MonsterModApplyBleed"] = "放血之",
        ["MonsterModApplyFreeze"] = "冰凍之",
        ["MonsterModApplyStun"] = "衝擊之",
        ["MonsterModAreaOfEffect"] = "巨人之",
        ["MonsterModAttackCastMovementSpeed"] = "快速的",
        ["MonsterModSkillRepeat"] = "回聲的",
        ["MonsterModAdditionalProjectiles"] = "分裂之",
        ["MonsterModDamageLeechedAsLife"] = "鯽魚的",
        ["MonsterModCannotLeech"] = "凝血之",
        ["MonsterModGainCharges"] = "充電的",
        ["MonsterModEnduranceChargeGain"] = "耐久之",
        ["MonsterModFrenzyChargeGain"] = "狂怒之",
        ["MonsterModPowerChargeGain"] = "暴擊之",
        ["MonsterModCannotBeSlowed"] = "無阻的",
        ["MonsterModCannotBeStunned"] = "堅定不移的",
        ["MonsterModFrenzied"] = "激怒的",
        ["MonsterModAlwaysCrit"] = "死亡之",
        ["MonsterModApplyBlind"] = "盲目之",
        ["MonsterModNoExtraDamageFromCrits"] = "堅韌之",
        ["MonsterModHexproof"] = "無咒的",
        ["MonsterModAdditionalChain"] = "連鎖的",
        ["MonsterModProjectilesGainDamage"] = "狙擊之",
        ["MonsterModDamagePerMissingLife"] = "劊子手的",
        ["MonsterModRemoveChargesOnHit"] = "精神之",
        ["MonsterModCorruptedBlood"] = "腐化的",
        ["MonsterModSpellResistant"] = "法術抵抗",
        ["MonsterModAttackBlock"] = "堅定的",
        ["MonsterModReflectNonDamagingAilments"] = "反射的",
        ["MonsterModReflectHexes"] = "鏡像的",
        ["MonsterModSpeedAura"] = "迅捷之",
        ["MonsterModEnergyShieldAura"] = "紀律之",
        ["MonsterModApplyRandomMark"] = "印記的",
        ["MonsterModAccuracyAndCritAura"] = "精密之",
        ["MonsterModFlameBeacon"] = "烈焰死亡之",
        ["MonsterModFrostBeacon"] = "冰緩死亡之",
        ["MonsterModLightningBeacon"] = "感電死亡之",
        ["MonsterModTreantHorde"] = "樹人保護的",
        ["MonsterModGraspingVines"] = "藤蔓的",
        ["MonsterModHinderAura"] = "阻礙之",
        ["MonsterModPhysicalDamageAura"] = "傷害之",
        ["MonsterModSoulConduit"] = "造靈之體",
        ["MonsterModStrongerMinions"] = "男爵夫人的",
        ["MonsterModRevivesMinions"] = "監督者之",
        ["MonsterModSkeletonZombieSummons"] = "不死之",
        ["MonsterModHealingAura"] = "恢復之",
        ["MonsterModPreventRecoveryAura"] = "劊子手之",
        ["MonsterModTemporalAura"] = "短暫",
        ["MonsterModSoulEater"] = "噬魂者",
        ["MonsterModManaSiphonAura"] = "虹吸的",
        ["MonsterModBenevolentGuardian"] = "刀槍不入",
        ["MonsterModRemoveFlaskChargeAura"] = "乾旱之",
        ["MonsterModEmpoweringMinions"] = "賦予之",
        ["MonsterModShockedGroundOnDeath"] = "雷靈之道之",
        ["MonsterModBurningGroundOnDeath"] = "火靈之道之",
        ["MonsterModBurningGroundOnDeathSanctum"] = "火靈之道之",
        ["MonsterModChilledGroundOnDeath"] = "冰靈之道之",
        ["MonsterModConsecratedGround"] = "奉獻地面的",
        ["MonsterModBurningGroundTrail"] = "火靈之道的",
        ["MonsterModChilledGroundTrail"] = "冰靈之道的",
        ["MonsterModShockedGroundTrail"] = "雷靈之道的",
        ["MonsterModEnergyShieldStunNova"] = "秘能能量之",
        ["MonsterModInfernoBolt"] = "烈焰報復的",
        ["MonsterModSnowBolt"] = "冰霜報復的",
        ["MonsterModLightningMirage"] = "閃電報復的",
        ["MonsterModIcePrison"] = "冰牢的",
        ["MonsterModToxicVolatiles"] = "死亡時腐蝕球",
        ["MonsterModToxicVolatilesSanctum"] = "死亡時腐蝕球",
        ["MonsterModShroudWalker"] = "迷霧之體的",
        ["MonsterModHexingEffigy"] = "詛咒的",
        ["MonsterModMirrorImage"] = "鏡像幻影之",
        ["MonsterModFireMortar"] = "轟炸之",
        ["MonsterModDetonateCorpses"] = "爆破之",
        ["MonsterModMagmaBarrier"] = "阻礙之",
        ["MonsterModVolatileFlameblood"] = "易爆",
        ["MonsterModStormHerald"] = "暴風使徒",
        ["MonsterModExplodingCrystals"] = "結晶的",
        ["MonsterModHeraldingMinionTotems"] = "先鋒的",
        ["MonsterModFinalGasp"] = "再生之",
        ["MonsterModBerserker"] = "暴徒的",
        ["MonsterModDamageTypeCycling"] = "環形之",
        ["MonsterModSummonEffigy"] = "雕像之",
        ["MonsterModFleeing"] = "逃脫之",
        ["MonsterModLunarisTouched"] = "月神之觸",
        ["MonsterModSolarisTouched"] = "日神之觸",
        ["MonsterModArakaaliTouched"] = "艾爾卡莉之觸",
        ["MonsterModBrineKingTouched"] = "海洋王之觸",
        ["MonsterModTukohamaTouched"] = "圖克哈瑪之觸",
        ["MonsterModAbberathTouched"] = "艾貝拉斯之觸",
        ["MonsterModShakariTouched"] = "夏卡莉之觸",
        ["MonsterModInnocenceTouched"] = "善之觸",
        ["MonsterModKitavaTouched"] = "奇塔弗之觸",
        ["MonsterModSpiritWalkers"] = "光譜",
        ["MonsterModUnionOfSouls"] = "賦予的",
        ["MonsterModAstralDaemon"] = "星界之觸",
    };

    /// <summary>Localized stat_descriptions blocks (same syntax as the game text files) for the stats these affixes roll.</summary>
    public const string StatDescriptionsText = """
description
	1 monster_base_block_%
	1
		# "{0}% 攻击伤害格挡率"
description
	1 damage_+%
	2
		1|# "伤害提高 {0}%"
		#|-1 "伤害降低 {0}%" negate 1
description
	1 physical_damage_+%
	2
		1|# "全局物理伤害提高 {0}%"
		#|-1 "全局物理伤害降低 {0}%" negate 1
description
	1 attack_speed_+%
	2
		1|# "攻击速度加快 {0}%"
		#|-1 "攻击速度减慢 {0}%" negate 1
description
	1 accuracy_rating_+%
	2
		1|# "命中值提高 {0}%"
		#|-1 "命中值降低 {0}%" negate 1
description
	1 base_cast_speed_+%
	2
		1|# "施法速度加快 {0}%"
		#|-1 "施法速度减慢 {0}%" negate 1
description
	1 critical_strike_chance_+%
	2
		1|# "全域暴击率提高 {0}%"
		#|-1 "全域暴击率降低 {0}%" negate 1
description
	1 evasion_rating_+%
	2
		1|# "该装备的闪避值提高 {0}%"
		#|-1 "该装备的闪避值降低 {0}%" negate 1
description
	1 energy_shield_delay_-%
	2
		1|# "能量护盾提前 {0}% 开始充能"
		#|-1 "能量护盾延后 {0}% 开始充能" negate 1
description
	1 maximum_life_+%
	2
		1|# "生命上限提高 {0}%"
		#|-1 "生命上限降低 {0}%" negate 1
description
	1 base_resist_all_elements_%
	1
		# "{0:+d}% 所有元素抗性"
description
	1 base_fire_damage_resistance_%
	1
		# "{0:+d}% 火焰抗性"
description
	1 base_cold_damage_resistance_%
	1
		# "{0:+d}% 冰霜抗性"
description
	1 base_lightning_damage_resistance_%
	1
		# "{0:+d}% 闪电抗性"
description
	1 base_chaos_damage_resistance_%
	1
		# "{0:+d}% 混沌抗性"
description
	1 chill_effectiveness_on_self_+%
	2
		1|# "你受到的冰缓效果提高 {0}%"
		#|-1 "你受到的冰缓效果降低 {0}%" negate 1
description
	1 life_leech_from_any_damage_permyriad
	1
		1|# "伤害的 {0}% 转化为生命偷取" divide_by_one_hundred 1
description
	1 number_of_chains
	1
		1|# "技能可以连锁弹射 {0:+d} 次"
description
	1 number_of_additional_projectiles
	2
		1 "技能可以额外发射 1 个投射物"
		2|# "技能可以额外发射 {0} 个投射物"
description
	1 base_movement_velocity_+%
	2
		1|# "移动速度加快 {0}%"
		#|-1 "移动速度减慢 {0}%" negate 1
description
	1 projectile_chain_from_terrain_chance_%
	2
		0|99 "投射物击中地形有 {0}% 的几率产生连锁效果"
		100|# "投射物击中地形产生连锁效果"
description
	1 add_frenzy_charge_on_skill_hit_%
	1
		1|# "击中时有 {0}% 的几率获得狂怒球"
description
	1 always_ignite
	1
		# "你的击中始终具有点燃效果"
description
	1 always_shock
	1
		# "你的击中始终具有感电效果"
description
	1 always_stun
	1
		1|# "击中时必定晕眩敌人"
description
	1 base_self_freeze_duration_-%
	2
		1|# "你被冻结的持续时间缩短 {0}%"
		#|-1 "你被冻结的持续时间延长 {0}%" negate 1
description
	1 base_self_ignite_duration_-%
	2
		1|# "你被点燃的持续时间缩短 {0}%"
		#|-1 "你被点燃的持续时间延长 {0}%" negate 1
description
	1 base_skill_area_of_effect_+%
	2
		1|# "效果区域扩大 {0}%"
		#|-1 "效果区域缩小 {0}%" negate 1
description
	1 skill_repeat_count
	2
		# "技能重複施放 {0} 次"
		2|# "技能額外重複施放 {0} 次"
description
	1 physical_damage_%_to_add_as_fire
	1
		1|# "获得额外火焰伤害，其数值等同于物理伤害的 {0}%"
description
	1 physical_damage_%_to_add_as_cold
	1
		1|# "获得额外冰霜伤害，其数值等同于物理伤害的 {0}%"
description
	1 physical_damage_%_to_add_as_lightning
	1
		1|# "获得额外闪电伤害，其数值等同于物理伤害的 {0}%"
description
	1 life_regeneration_rate_per_minute_%
	2
		1|# "每秒再生 {0}% 生命" per_minute_to_per_second_2dp_if_required 1
		#|-1 "每秒再生 {0}% 生命" per_minute_to_per_second_2dp_if_required 1
description
	2 base_chance_to_freeze_% always_freeze
	3
		# 1|# "击中敌人始终造成冻结状态"
		100|# 0 "始终造成冻结状态"
		1|99 0 "有 {0}% 的几率造成冻结状态" canonical_stat 1
description
	1 always_crit
	1
		1|# "永远暴击"
description
	1 base_actor_scale_+%
	2
		1|# "角色体型增大 {0}%"
		#|-1 "角色体型缩小 {0}%" negate 1
description
	1 life_leech_speed_+%
	2
		1|# "生命偷取的每秒总恢复量提高 {0}%"
		#|-1 "生命偷取的每秒总恢复量降低 {0}%" negate 1
description
	1 base_cannot_be_stunned
	1
		# "免疫晕眩"
description
	1 base_damage_taken_+%
	2
		1|# "承受伤害提高 {0}%"
		#|-1 "承受伤害降低 {0}%" negate 1
description
	1 base_additional_physical_damage_reduction_%
	1
		# "{0}% 额外物理伤害减免"
description
	1 cannot_have_life_leeched_from
	1
		# "敌人无法偷取你的生命"
description
	1 reflect_hexes_chance_%
	1
		# "有 {0}% 的几率反射魔蛊"
description
	3 bleed_on_hit_with_attacks_% global_bleed_on_hit cannot_cause_bleeding
	4
		# # !0 "攻击不能导致流血"
		# !0 0 "攻击导致流血"
		100|# 0 0 "攻击导致流血"
		# 0 0 "攻击有 {0}% 的几率导致流血"
description
	1 physical_damage_%_to_add_as_random_element
	1
		1|# "获得等同 {0}% 物理伤害的 1 个随机元素伤害"
description
	1 global_chance_to_blind_on_hit_%
	1
		# "击中时有 {0}% 的几率使敌人致盲"
description
	1 bleeding_damage_+%
	2
		1|# "流血伤害提高 {0}%"
		#|-1 "流血伤害降低 {0}%" negate 1
description
	1 global_poison_on_hit
	1
		# "击中时使目标中毒"
description
	1 base_poison_damage_+%
	2
		1|# "中毒伤害提高 {0}%"
		#|-1 "中毒伤害降低 {0}%" negate 1
description
	1 action_speed_cannot_be_reduced_below_base
	1
		1|# "你的行动速度无法被减速至基础以下"
description
	1 movement_speed_cannot_be_reduced_below_base
	1
		1|# "你的移动速度加成不会让你减速至基础速度以下"
description
	1 flask_charges_recovered_per_3_seconds
	2
		1 "药剂每 3 秒获得 1 次充能"
		# "药剂每 3 秒获得 {0} 次充能"
description
	1 projectile_damage_+%_max_as_distance_travelled_increases
	1
		1|# "投射物的伤害随着飞行距离提升，\n击中目标时最多提高 {0}%"
description
	1 self_take_no_extra_damage_from_critical_strikes
	1
		# "不会受到暴击所造成的额外暴击伤害"
description
	1 action_speed_-%
	2
		1|# "減少 {0}% 行動速度"
		#|-1 "增加 {0}% 行動速度" negate 1
description
	1 archnemesis_cannot_recover_life_or_energy_shield_above_%
	1
		# "生命和能量护盾不能恢复到 {0}% 以上"
description
	1 base_cooldown_speed_+%
	2
		1|# "冷却回复速度加快 {0}%"
		#|-1 "冷却回复速度减慢 {0}%" negate 1
description
	1 blind_effect_+%
	2
		1|# "致盲效果提高{0}%"
		#|-1 "致盲效果减少{0}%" negate 1
description
	1 chance_to_crush_on_hit_%
	3
		1|99 "击中时有{0}%的几率碾压"
		100|# "击中时碾压"
		#|-1 "击中时有{0}%的几率碾压"
description
	1 cold_exposure_on_hit_magnitude
	1
		#|-10 "击中时施加冰霜曝露，使冰霜抗性降低 {0}%"
description
	1 debuff_time_passed_+%
	2
		1|# "你身上的减益效果消失速度加快 {0}%"
		#|-1 "你身上的减益效果消失速度减慢 {0}%" negate 1
description
	1 fire_exposure_on_hit_magnitude
	1
		#|-10 "击中时施加火焰曝露，适配 {0}% 的火焰抗性"
description
	1 gain_endurance_charge_per_second_if_have_been_hit_recently
	2
		1 "若你近期被击中，则每秒获得 {0} 个耐力球"
		2|# "若你近期被击中，则每秒获得 {0} 个耐力球"
description
	1 lightning_exposure_on_hit_magnitude
	1
		#|-10 "击中时施加闪电曝露，适配 {0}% 的闪电抗性"
description
	1 maximum_life_%_to_add_as_maximum_energy_shield
	1
		# "获得等同 {0}% 最大生命的额外能量护盾"
description
	1 non_chaos_damage_to_add_as_chaos_damage_%
	1
		# "获得额外混沌伤害，其数值等同于非混沌伤害的 {0}%"
description
	1 reflect_non_damaging_ailments_%_chance
	2
		1|99 "有 {0}% 的几率把非伤害型异常状态反射给敌人"
		100|# "反射非伤害型异常状态"
description
	1 shocked_effect_on_self_+%
	2
		1|# "你受到的感电效果提高 {0}%"
		#|-1 "你受到的感电效果降低 {0}%" negate 1
description
	1 keystone_elemental_equilibrium
	1
		# "元素之相"
description
	1 hexproof
	1
		# "无咒的"
""";
}
