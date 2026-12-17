using System;
using System.Collections.Generic;
using System.Linq;

namespace EarlyExploration.Core;

/// <summary>
/// The rules for one zone's open day. Days are counted as the game shows them: day 1 is the first day after the
/// disaster. The game's clock counts from 0 and a condition set holds a zone shut while clock day &lt; SurvivalToDay,
/// so opening on shown day N means SurvivalToDay N - 1.
/// </summary>
public static class ZonePlan
{
    /// <summary>The setting that leaves a zone to the game's rule.</summary>
    public const int GameRule = 0;

    public const int LatestDay = 100;

    /// <summary>The SurvivalToDay that opens the zone on <paramref name="openDay"/>; null keeps the game's value.</summary>
    public static int? DayGate(int openDay) => openDay > GameRule ? openDay - 1 : null;

    /// <summary>Whether the zone's story lock should be lifted now. Never before the disaster.</summary>
    public static bool IsOpenDay(int openDay, bool isAfterDisaster, int clockDay) =>
        openDay > GameRule && isAfterDisaster && clockDay + 1 >= openDay;

    private const int Veteran = 4;
    private const int Cat = 5;

    /// <summary>
    /// Whether the zone settings apply to a run with this protagonist (the save's PlayerSelectId). The cat's map follows
    /// CatExploreEntryRule, which none of the zone tags change, so the cat's runs keep the game's rules.
    /// </summary>
    public static bool UsesSettings(int playerSelectId) => playerSelectId != Cat;

    /// <summary>Whether the run is the Veteran's, whose zones open through his Combat Plan (see Zones).</summary>
    public static bool IsVeteran(int playerSelectId) => playerSelectId == Veteran;

    /// <summary>
    /// Each zone's setting for a story run in this save. A zone the game only opens on the Winter Rules keeps the game's
    /// rule in an Autumn Rules save, so its setting can't open it there or start the way out early. On the Veteran's run
    /// a zone with no Combat Plan tag keeps the game's rule in any save.
    /// </summary>
    public static IReadOnlyDictionary<int, int> ForSave(IReadOnlyDictionary<int, int> settings, bool isWinterSave, bool isVeteran = false) =>
        Zones.All
            .Where(zone => settings.ContainsKey(zone.MapPointId))
            .ToDictionary(zone => zone.MapPointId, zone => KeepsGameRule(zone, isWinterSave, isVeteran) ? GameRule : settings[zone.MapPointId]);

    private static bool KeepsGameRule(Zone zone, bool isWinterSave, bool isVeteran) =>
        isVeteran ? zone.VeteranTag == null : zone.IsWinterOnly && !isWinterSave;

    /// <summary>
    /// The tags that open a zone: the map point's UnlockTag and its condition set's EventTags, the same ones the story
    /// event adds. On the Veteran's run his Combat Plan tag for the zone is added too, since his map reads that one.
    /// </summary>
    public static IEnumerable<string?> OpenTags(Zone zone, string? unlockTag, IEnumerable<string?> eventTags, bool isVeteran)
    {
        var tags = new List<string?> { unlockTag };

        tags.AddRange(eventTags);

        if (isVeteran) tags.Add(zone.VeteranTag);

        return tags;
    }

    /// <summary>The zone's unlock tags the run does not have yet, each once.</summary>
    public static IReadOnlyList<string> MissingTags(IEnumerable<string?> zoneTags, Func<string, bool> hasTag) =>
        zoneTags.Where(tag => !string.IsNullOrEmpty(tag)).Select(tag => tag!).Distinct().Where(tag => !hasTag(tag)).ToList();
}

/// <summary>
/// Remembers each condition set's own SurvivalToDay the first time it is seen, so a zone set back to the game's rule
/// gets the game's value back. Entries are told apart by object (a table reload builds fresh ones holding the game's
/// values), and a value this mod wrote is never taken for the game's.
/// </summary>
public sealed class DayGates
{
    private readonly Dictionary<long, int> _gameValues = new();

    /// <summary>The value to write into the entry now, or null when it already holds the right one.</summary>
    public int? Target(long entry, int current, int openDay)
    {
        if (!_gameValues.TryGetValue(entry, out var gameValue))
        {
            gameValue = current;
            _gameValues[entry] = gameValue;
        }

        var target = ZonePlan.DayGate(openDay) ?? gameValue;

        return target == current ? null : target;
    }

    /// <summary>Whether <paramref name="value"/> is what the entry held the first time it was seen, which is the game's value.</summary>
    public bool IsGameValue(long entry, int value) => _gameValues.TryGetValue(entry, out var gameValue) && gameValue == value;
}

/// <summary>
/// What Mod Manager was last told about each condition set's SurvivalToDay. A row is reported again only when the
/// value it holds changes, since reporting the same value again would count as a newer write by this mod.
/// </summary>
public sealed class GateReports
{
    private readonly Dictionary<int, int> _reported = new();

    /// <summary>True when the row holds something other than what was last reported for it, and notes the new value.</summary>
    public bool IsChange(int row, int value)
    {
        if (_reported.TryGetValue(row, out var last) && last == value) return false;

        _reported[row] = value;

        return true;
    }
}
