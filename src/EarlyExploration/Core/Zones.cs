using System.Collections.Generic;

namespace EarlyExploration.Core;

/// <summary>
/// One exploration zone on the post-disaster map: its map point id in the game's MapPoint table and its config key.
/// <paramref name="IsWinterOnly"/> marks a zone the game only opens in saves on the Winter Rules.
/// </summary>
public sealed record Zone(int MapPointId, string Key, string English, string Chinese, string GameRule, string GameRuleChinese, bool IsWinterOnly = false);

/// <summary>
/// The post-disaster zones the story opens over time. Each map point names a condition set whose SurvivalToDay holds
/// it shut until that day, and the story ones also need a tag (School_Open and the like) that a story event adds. The
/// Gas Station is left out: in story runs the game never shows it (no unlock tag, never marked unlocked), and only the
/// endless mode's start event gives its tag. The Hospital's tag is Hospital_MapOpen, which the game adds from day 32
/// (GlobalSetting Explore_HospitalDayOpen, BattleLogicWorld.SyncHospitalMapOpenTag). The base's tag, MilitaryBase_Open,
/// comes from the day 55 text message (event 71905), which GameKey.LegacyBlockedEvents keeps out of Autumn Rules saves.
/// </summary>
public static class Zones
{
    public static readonly IReadOnlyList<Zone> All = new[]
    {
        new Zone(1000, "HardwareStore", "Hardware Store", "社区检修小屋", "day 5", "第 5 天"),
        new Zone(1004, "DesertedSupermarket", "Deserted Supermarket", "残破超市", "through the story, not before day 5", "随剧情开放，最早第 5 天"),
        new Zone(1002, "AbandonedSchool", "Abandoned School", "废弃学校", "through the story", "随剧情开放"),
        new Zone(1005, "AbandonedHospital", "Abandoned Hospital", "废弃医院", "day 32", "第 32 天"),
        new Zone(1003, "TechCompany", "Tech Company", "科技公司", "through the story", "随剧情开放"),
        new Zone(1006, "OutskirtsSupplyBase", "Outskirts Supply Base", "城郊装备基地", "day 55, only in saves on the Winter Rules", "第 55 天，仅限冬季规则的存档", IsWinterOnly: true),
    };
}
