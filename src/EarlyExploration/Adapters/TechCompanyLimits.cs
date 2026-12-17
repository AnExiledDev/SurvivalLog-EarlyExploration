using System;
using System.Collections.Generic;
using System.Linq;
using EarlyExploration.Core;
using ExiledToolkit;
using ExiledToolkit.Kit;
using GameCore.HotUpdate;

namespace EarlyExploration.Adapters;

/// <summary>
/// Writes the two Tech Company settings into the game's tables (see TechCompany): the once a day list in GlobalSetting
/// and the turnstiles' item list in its condition set. The game reads both each time it checks, so a change applies at once.
/// Each entry gets the game's value back when its setting is off, and Mod Manager is told when an entry changes.
/// The work runs only when a setting changes or the game changes one of the two tables (see TableStamp); the rest of
/// the time the check stops after reading each table's address and version.
/// </summary>
internal sealed class TechCompanyLimits
{
    internal static bool ManyVisits;
    internal static bool NoBadge;

    private readonly FirstSeen<string> _gameLists = new();
    private readonly FirstSeen<IReadOnlyList<int>> _gameGateItems = new();
    private readonly Action<string, string, bool> _reportOnce;
    private readonly TableStamp _stamp = new();
    private readonly List<object> _writtenTables = new(2);
    private string? _reportedList;
    private string? _reportedGateItems;

    public TechCompanyLimits(Action<string, string, bool> reportOnce) => _reportOnce = reportOnce;

    public void Apply(ConfigManager configs, ModLog? log)
    {
        if (configs._Config_GlobalSetting_Dict is not { } settingsTable || configs._Config_ConditionSet_Dict is not { } conditionTable) return;

        var settingsAddress = settingsTable.Pointer.ToInt64();
        var settingsVersion = settingsTable._version;
        var conditionAddress = conditionTable.Pointer.ToInt64();
        var conditionVersion = conditionTable._version;
        var manyVisits = ManyVisits;
        var noBadge = NoBadge;

        if (_stamp.IsWritten(settingsAddress, settingsVersion, conditionAddress, conditionVersion, manyVisits, noBadge)) return;

        var hasList = KeepDailyOnceList(settingsTable, manyVisits, log);
        var hasGate = KeepGateItems(conditionTable, noBadge, log);

        // A missing entry is tried again next check, in case the table was still filling.
        if (!hasList || !hasGate) return;

        _stamp.Written(settingsAddress, settingsVersion, conditionAddress, conditionVersion, manyVisits, noBadge);

        // Holding the tables keeps them alive, so a new table can't be built at an address the stamp remembers.
        _writtenTables.Clear();
        _writtenTables.Add(settingsTable);
        _writtenTables.Add(conditionTable);
    }

    private bool KeepDailyOnceList(Il2CppSystem.Collections.Generic.Dictionary<string, Config_GlobalSetting> table, bool manyVisits, ModLog? log)
    {
        if (!table.TryGetValue(TechCompany.DailyOnceKey, out var entry) || entry == null)
        {
            if (manyVisits) _reportOnce("missing daily once", $"the game has no {TechCompany.DailyOnceKey} setting, so the Tech Company stays once a day", true);

            return false;
        }

        var current = entry._Params3_k__BackingField ?? "";
        var gameList = _gameLists.Remember(entry.Pointer.ToInt64(), current);

        if (manyVisits && !TechCompany.IsOnceADay(gameList)) _reportOnce("not daily once", $"the Tech Company is not once a day in this game version ({TechCompany.DailyOnceKey} is \"{gameList}\"), so there is nothing to change", false);

        var target = TechCompany.DailyOnceMaps(gameList, manyVisits);

        if (target != current)
        {
            entry._Params3_k__BackingField = target;
            log?.Write(target == gameList ? "Tech Company: back to one visit a day" : "Tech Company: any number of visits a day");
        }

        if (_reportedList == target) return true;

        _reportedList = target;

        const string field = nameof(Config_GlobalSetting.Params3);

        if (target == gameList) Claims.PutBack(Plugin.Guid, nameof(Config_GlobalSetting), TechCompany.DailyOnceKey, field);
        else Claims.Wrote(Plugin.Guid, nameof(Config_GlobalSetting), TechCompany.DailyOnceKey, field, target);

        return true;
    }

    private bool KeepGateItems(Il2CppSystem.Collections.Generic.Dictionary<int, Config_ConditionSet> table, bool noBadge, ModLog? log)
    {
        if (!table.TryGetValue(TechCompany.GateConditionSetId, out var entry) || entry == null || entry._BagRequire_k__BackingField is not { } items)
        {
            if (noBadge) _reportOnce("missing gate", $"the Tech Company turnstiles check (condition set {TechCompany.GateConditionSetId}) is not in the game's tables, so the turnstiles still need the Staff Badge", true);

            return false;
        }

        var current = ToList(items);
        var gameItems = _gameGateItems.Remember(entry.Pointer.ToInt64(), current);

        if (noBadge && !gameItems.Contains(TechCompany.BadgeItemId)) _reportOnce("no badge", $"the Tech Company turnstiles do not need the Staff Badge ({TechCompany.BadgeItemId}) in this game version, so there is nothing to change", false);

        var target = TechCompany.GateItems(gameItems, noBadge);
        var isGameValue = target.SequenceEqual(gameItems);

        if (!target.SequenceEqual(current))
        {
            items.Clear();

            foreach (var id in target) items.Add(id);

            log?.Write(isGameValue ? "Tech Company: the turnstiles need the Staff Badge again" : "Tech Company: the turnstiles open without the Staff Badge");
        }

        var reported = string.Join(",", target);

        if (_reportedGateItems == reported) return true;

        _reportedGateItems = reported;

        const string field = nameof(Config_ConditionSet.BagRequire);

        if (isGameValue) Claims.PutBack(Plugin.Guid, nameof(Config_ConditionSet), TechCompany.GateConditionSetId, field);
        else Claims.Wrote(Plugin.Guid, nameof(Config_ConditionSet), TechCompany.GateConditionSetId, field, reported);

        return true;
    }

    private static IReadOnlyList<int> ToList(Il2CppSystem.Collections.Generic.List<int> items)
    {
        var list = new List<int>(items.Count);

        for (var i = 0; i < items.Count; i++) list.Add(items[i]);

        return list;
    }
}
