using System;
using System.Collections.Generic;
using EarlyExploration.Core;
using ExiledToolkit;
using ExiledToolkit.Game;
using ExiledToolkit.Kit;
using GameCore.HotUpdate;
using GameCore.HotUpdate.Battle;
using GameCore.HotUpdate.Battle.Logic;
using Il2CppInterop.Runtime.Attributes;
using UnityEngine;

namespace EarlyExploration.Adapters;

/// <summary>
/// Opens each zone on its set day. The day lock lives in the zone's condition set (SurvivalToDay), which the explore
/// map and the trip check both read, so it is rewritten in the game's table: checked every second, since the tables
/// load after the plugin and a reload brings back the game's values. The story lock is a tag in the run's TagManager
/// (the map point's UnlockTag and the condition set's EventTag); on the open day the missing ones are added, the same
/// way the story event would, and they are saved with the run. The way out is the game's Noisemaker event, which
/// gives the front door its trip option; it is started on the earliest open day (see ExploreStart), along with the
/// workbench repair a Noisemaker needs (see WorkbenchStart). Endless, challenge and tutorial runs get the game's
/// day locks back, and so does the cat's run (see ZonePlan.UsesSettings). On the Veteran's run each zone also gets its
/// Combat Plan tag, the base keeps the game's rule, and the way out is left alone (see Zones and Check). The Outskirts
/// Supply Base only follows its setting in saves on the Winter Rules (see ZonePlan.ForSave). Each day lock is reported to Mod Manager when it changes, and one back at the game's counts as put
/// back. The same check keeps the Tech Company settings in the tables (see TechCompanyLimits).
/// </summary>
public sealed class ZoneOpener : MonoBehaviour
{
    private const double CheckSeconds = 1;
    private const double RetrySeconds = 30;

    internal static IReadOnlyDictionary<int, int> OpenDays = new Dictionary<int, int>();
    internal static ModLog? Log;

    private readonly DayGates _gates = new();
    private readonly GateReports _gateReports = new();
    private readonly HashSet<string> _reported = new();
    private readonly TechCompanyLimits _techCompany;
    private double _nextCheckAt;
    private double _nextStartAt;
    private bool _manualRewardTried;

    public ZoneOpener(IntPtr pointer) : base(pointer)
    {
        _techCompany = new TechCompanyLimits(ReportOnce);
    }

    private void Update()
    {
        var now = Clock.Now;

        if (now < _nextCheckAt) return;

        _nextCheckAt = now + CheckSeconds;

        try
        {
            Check();
        }
        catch (Exception ex)
        {
            ReportOnce("failure " + ex.GetType().FullName + ex.Message, "the zone check failed, so zones may not open on your days for now (each different failure is logged once): " + ex, isError: true);
        }
    }

    private void Check()
    {
        var configs = GameSingleton.Existing<ConfigManager>();
        var mapPoints = configs?._Config_MapPoint_Dict;
        var conditions = configs?._Config_ConditionSet_Dict;

        if (mapPoints == null || conditions == null || mapPoints.Count == 0) return;

        _techCompany.Apply(configs!, Log);

        var run = CurrentRun();

        if (run.Kind == RunKind.Loading)
        {
            _manualRewardTried = false;

            return;
        }

        var openDays = ZonePlan.ForSave(OpenDays, run.IsWinterSave, run.IsVeteran);

        foreach (var zone in Zones.All)
        {
            if (!openDays.TryGetValue(zone.MapPointId, out var setting)) continue;

            if (!mapPoints.TryGetValue(zone.MapPointId, out var mapPoint) || mapPoint == null)
            {
                ReportOnce($"missing {zone.Key}", $"{zone.English} (map point {zone.MapPointId}) is not in the game's tables, so this mod can't change when it opens", isError: true);

                continue;
            }

            var openDay = run.Kind == RunKind.Story ? setting : ZonePlan.GameRule;

            var conditionId = mapPoint._ConditionSetId_k__BackingField;

            conditions.TryGetValue(conditionId, out var condition);

            if (condition != null) SetDayGate(zone, conditionId, condition, openDay);

            if (run is { Tags: { } tags, Clock: { } clock } && ZonePlan.IsOpenDay(openDay, clock.WorldStateType != WorldStateType.PreDisaster, clock.GetDay())) LiftStoryLock(zone, tags, mapPoint, condition, run.IsVeteran);
        }

        // The Veteran's opening (reward set 72541) gives CanExplore, and his workbench has its own repair (reward set
        // 72645), so the Noisemaker event and the workbench manual are for the other characters only.
        if (run.Kind != RunKind.Story || run.IsVeteran) return;

        var earliest = ExploreStart.EarliestOpenDay(openDays.Values);

        StartWorkbenchRepair(run, earliest);
        StartExploreEvent(run, configs!, earliest);
    }

    /// <summary>
    /// Gives the workbench manual's reward on the earliest open day, so the workbench can be repaired and a
    /// Noisemaker made (see WorkbenchStart). The reward adds WorkDeskBook first thing, so it runs once per run, and it is tried at most once per load.
    /// </summary>
    private void StartWorkbenchRepair(Run run, int? earliest)
    {
        if (run is not { Tags: { } tags, Clock: { } clock, Rewards: { } rewards }) return;

        var clockDay = clock.GetDay();
        var isAfterDisaster = clock.WorldStateType != WorldStateType.PreDisaster;
        var hasManual = tags.HasTag(WorkbenchStart.ManualTag);
        var isFixed = tags.HasTag(WorkbenchStart.FixedTag);

        if (!WorkbenchStart.ShouldStart(earliest, isAfterDisaster, clockDay, hasManual, isFixed, _manualRewardTried)) return;

        _manualRewardTried = true;
        rewards.ExecuteRewardSet(WorkbenchStart.ManualFoundRewardSetId, 0, 1f, 1f, 1f, 1f, false, false, 0, false, null);

        if (tags.HasTag(WorkbenchStart.ManualTag))
        {
            Log?.Write($"day {clockDay + 1}: gave the workbench manual's reward, so the workbench can be repaired and a Noisemaker made");

            return;
        }

        ReportOnce("manual reward refused", $"the workbench manual's reward ({WorkbenchStart.ManualFoundRewardSetId}) did not add {WorkbenchStart.ManualTag}, so the workbench can only be repaired the normal way", isError: true);
    }

    /// <summary>
    /// Starts the game's Noisemaker event on the earliest open day, so the front door offers a trip. Each character has
    /// its own copy and the game refuses the others, so each is tried until one starts. Its day condition is lowered
    /// only for the call and put straight back, so no other run sees the change.
    /// </summary>
    private void StartExploreEvent(Run run, ConfigManager configs, int? earliest)
    {
        if (run is not { Tags: { } tags, Clock: { } clock, Events: { } events }) return;

        var now = Clock.Now;

        if (now < _nextStartAt) return;

        if (configs._Config_Event_Dict is not { } eventTable || events._Configs_k__BackingField is not { } setups) return;

        var copies = new List<(int Id, int GameDay, DynamicEventConfig Setup)>();
        var hasFired = false;

        foreach (var id in ExploreStart.EventIds)
        {
            if (events.HasEventFired(id)) hasFired = true;

            if (eventTable.TryGetValue(id, out var row) && row != null && setups.TryGetValue(id, out var setup) && setup != null) copies.Add((id, row._DataMin_k__BackingField, setup));
        }

        if (copies.Count == 0)
        {
            ReportOnce("missing event", $"none of the Noisemaker events ({string.Join(", ", ExploreStart.EventIds)}) is set up in this run, so you can only leave the shelter the normal way", isError: true);

            return;
        }

        var clockDay = clock.GetDay();
        var isAfterDisaster = clock.WorldStateType != WorldStateType.PreDisaster;
        var canExplore = tags.HasTag(ExploreStart.CanExploreTag);
        var tried = false;

        foreach (var (id, gameDay, setup) in copies)
        {
            if (!ExploreStart.ShouldStart(earliest, gameDay, isAfterDisaster, clockDay, canExplore, hasFired)) continue;

            tried = true;

            if (!TryStart(events, id, setup, clockDay)) continue;

            Log?.Write($"day {clockDay + 1}: started the Noisemaker event ({id}), so the front door offers a trip once one is made");

            return;
        }

        if (!tried) return;

        _nextStartAt = now + RetrySeconds;
        ReportOnce($"event refused {clockDay}", $"day {clockDay + 1}: the game has not started a Noisemaker event yet, so it is tried again every {RetrySeconds:0} seconds", isError: false);
    }

    private static bool TryStart(DynamicEventManager events, int id, DynamicEventConfig setup, int clockDay)
    {
        var dayChecks = new List<(DataCheckCondition Check, int Was)>();

        if (setup._DynamicConditions_k__BackingField is { } conditions)
        {
            for (var i = 0; i < conditions.Count; i++)
            {
                if (conditions[i]?.TryCast<DataCheckCondition>() is { } check) dayChecks.Add((check, check._DataMin_k__BackingField));
            }
        }

        try
        {
            foreach (var (check, _) in dayChecks) check._DataMin_k__BackingField = clockDay;

            return events.TryTriggerEventImmediately(id, true);
        }
        finally
        {
            foreach (var (check, was) in dayChecks) check._DataMin_k__BackingField = was;
        }
    }

    [HideFromIl2Cpp]
    private void SetDayGate(Zone zone, int conditionId, Config_ConditionSet condition, int openDay)
    {
        var entry = condition.Pointer.ToInt64();
        var held = condition._SurvivalToDay_k__BackingField;

        if (_gates.Target(entry, held, openDay) is { } target)
        {
            condition._SurvivalToDay_k__BackingField = target;
            held = target;
            Log?.Write(openDay == ZonePlan.GameRule
                ? $"{zone.English}: back to its normal opening day"
                : $"{zone.English}: opens on day {openDay}");
        }

        if (_gateReports.IsChange(conditionId, held)) ReportDayGate(conditionId, held, _gates.IsGameValue(entry, held));
    }

    private static void ReportDayGate(int conditionId, int value, bool isGameValue)
    {
        const string table = nameof(Config_ConditionSet);
        const string field = nameof(Config_ConditionSet.SurvivalToDay);

        if (isGameValue) Claims.PutBack(Plugin.Guid, table, conditionId, field);
        else Claims.Wrote(Plugin.Guid, table, conditionId, field, value);
    }

    private static void LiftStoryLock(Zone zone, TagManager tags, Config_MapPoint mapPoint, Config_ConditionSet? condition, bool isVeteran)
    {
        var eventTags = new List<string?>();

        if (condition?._EventTag_k__BackingField is { } gameEventTags)
        {
            foreach (var tag in gameEventTags) eventTags.Add(tag);
        }

        var zoneTags = ZonePlan.OpenTags(zone, mapPoint._UnlockTag_k__BackingField, eventTags, isVeteran);
        var missing = ZonePlan.MissingTags(zoneTags, tags.HasTag);

        if (missing.Count == 0) return;

        var gameList = new Il2CppSystem.Collections.Generic.List<string>();

        foreach (var tag in missing) gameList.Add(tag);

        tags.AddTags(gameList);
        Log?.Write($"{zone.English}: opened, added {string.Join(", ", missing)}");
    }

    private enum RunKind
    {
        /// <summary>No run loaded yet, or one still loading: the tables are left as they are.</summary>
        Loading,

        /// <summary>A story run (casual included, the Veteran's too): zones open on their set days.</summary>
        Story,

        /// <summary>Endless, challenge, tutorial, or the cat's story: the game's day locks are put back.</summary>
        Other,
    }

    private readonly record struct Run(RunKind Kind, TagManager? Tags = null, GameTimeManager? Clock = null, DynamicEventManager? Events = null, RewardSetManager? Rewards = null, bool IsWinterSave = false, bool IsVeteran = false);

    private static Run CurrentRun()
    {
        var main = GameSingleton.Existing<BattleMain>();
        var world = GameSingleton.Existing<BattleLogicWorld>();
        var save = GameSingleton.Existing<GameSaveManager>()?.gameSave;

        if (main == null || !main._IsLoadingFinished || main.IsGameOver) return new Run(RunKind.Loading);

        if (world == null || !world.IsUpdate || save == null) return new Run(RunKind.Loading);

        if (world.GameModeKey != GameMode.Default || save.EndlessActive || save.ChallengeTargetId > 0 || !ZonePlan.UsesSettings(save.PlayerSelectId)) return new Run(RunKind.Other);

        var tags = world._TagManager;
        var clock = world._GameTimeManager;

        return tags == null || clock == null ? new Run(RunKind.Loading) : new Run(RunKind.Story, tags, clock, world._DynamicEventManager, world._RewardSetManager, GameKey.IsCurrentWinterSave, ZonePlan.IsVeteran(save.PlayerSelectId));
    }

    private void ReportOnce(string key, string message, bool isError)
    {
        if (!_reported.Add(key)) return;

        if (isError) Log?.WriteError(message);
        else Log?.Write(message);
    }
}
