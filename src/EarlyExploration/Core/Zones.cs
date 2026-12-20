using System.Collections.Generic;

namespace EarlyExploration.Core;

// text-rules: the zone names and rules here go only into the config descriptions Plugin binds, which keep both languages.

/// <summary>
/// One exploration zone on the post-disaster map: its map point id in the game's MapPoint table and its config key.
/// <paramref name="IsWinterOnly"/> marks a zone the game only opens in saves on the Winter Rules.
/// <paramref name="VeteranTag"/> is the tag that marks its Combat Plan stop ready on the Veteran's run, and
/// <paramref name="VeteranRule"/> says when that normally happens; no tag means the zone keeps the game's rule for him.
/// </summary>
public sealed record Zone(
    int MapPointId,
    string Key,
    string English,
    string Chinese,
    string GameRule,
    string GameRuleChinese,
    bool IsWinterOnly = false,
    string? VeteranTag = null,
    string VeteranRule = "",
    string VeteranRuleChinese = "");

/// <summary>
/// The post-disaster zones the story opens over time. Each map point names a condition set whose SurvivalToDay holds
/// it shut until that day, and the story ones also need a tag (School_Open and the like) that a story event adds. The
/// Gas Station is left out: in story runs the game never shows it (no unlock tag, never marked unlocked), and only the
/// endless mode's start event gives its tag. The Hospital's tag is Hospital_MapOpen, which the game adds from day 32
/// (GlobalSetting Explore_HospitalDayOpen, BattleLogicWorld.SyncHospitalMapOpenTag). The base's tag, MilitaryBase_Open,
/// comes from the day 55 text message (event 71905), which GameKey.LegacyBlockedEvents keeps out of Autumn Rules saves.
///
/// The Veteran has the same zones, but his map lists one only when its Combat Plan stop is ready
/// (VetPlanProgress.TryExploreOpen, MarkerState): the stop's open tag, or for the Hardware Store TAG_VET_SCOUTED_rh,
/// which his drone adds when it flies over (VetCityMap.SettleScout). His trips skip the condition set
/// (VetPlanProgress.SkipsEntryRequirements), so for him a day lock does nothing. The base keeps the game's rule for him:
/// with MilitaryBase_Open, VetCityMap.BaseSeen is true, so SettleScout never adds TAG_VET_BASE_JAMMED and the
/// anti-jamming module events never start (71946, whose condition set 70928 also needs MilitaryBase_Open missing).
/// Without TAG_VET_DRONE_ANTIJAM, VetCityMap.LureBlockedReason won't let him lure his fifth horde.
/// </summary>
public static class Zones
{
    private const string PlanRule = "through his Combat Plan";
    private const string PlanRuleChinese = "随「作战计划」开放";

    public static readonly IReadOnlyList<Zone> All = new[]
    {
        new Zone(1000, "HardwareStore", "Hardware Store", "社区检修小屋", "day 5", "第 5 天", VeteranTag: "TAG_VET_SCOUTED_rh", VeteranRule: "once his Drone has scouted it", VeteranRuleChinese: "在无人机侦察过之后开放"),
        new Zone(1004, "DesertedSupermarket", "Deserted Supermarket", "残破超市", "through the story, not before day 5", "随剧情开放，最早第 5 天", VeteranTag: "Supermarket_Open", VeteranRule: PlanRule, VeteranRuleChinese: PlanRuleChinese),
        new Zone(1002, "AbandonedSchool", "Abandoned School", "废弃学校", "through the story", "随剧情开放", VeteranTag: "School_Open", VeteranRule: PlanRule, VeteranRuleChinese: PlanRuleChinese),
        new Zone(1005, "AbandonedHospital", "Abandoned Hospital", "废弃医院", "day 32", "第 32 天", VeteranTag: "Hospital_Open", VeteranRule: PlanRule, VeteranRuleChinese: PlanRuleChinese),
        new Zone(1003, "TechCompany", "Tech Company", "科技公司", "through the story", "随剧情开放", VeteranTag: "Office_Open", VeteranRule: PlanRule, VeteranRuleChinese: PlanRuleChinese),
        new Zone(1006, "OutskirtsSupplyBase", "Outskirts Supply Base", "城郊装备基地", "day 55, only in saves on the Winter Rules", "第 55 天，仅限冬季规则的存档", IsWinterOnly: true),
    };
}
