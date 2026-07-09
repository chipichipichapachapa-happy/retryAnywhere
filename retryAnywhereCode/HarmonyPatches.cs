using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Achievements;
using MegaCrit.Sts2.Core.Daily;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Screens.GameOverScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using MegaCrit.Sts2.Core.Nodes.Screens.Settings;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Runs.Metrics;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Managers;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace retryAnywhere.retryAnywhereCode;

[HarmonyPatch(typeof(RunManager), nameof(RunManager.EnterMapPointInternal), typeof(int), typeof(MapPointType), typeof(AbstractRoom), typeof(bool))]
public static class RunManagerEnterMapPointInternalPatch
{
    public static void Prefix(RunManager __instance, MapPointType pointType, AbstractRoom? preFinishedRoom, bool saveGame)
    {
        if (!saveGame || preFinishedRoom != null || __instance.NetService.Type != NetGameType.Singleplayer)
        {
            return;
        }

        try
        {
            SnapshotStore.SaveBeforeEnterMapPointSnapshot(__instance.ToSave(null), pointType);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Error($"Failed to save retryAnywhere snapshot: {ex}");
        }
    }
}

[HarmonyPatch(typeof(RunHistoryUtilities), nameof(RunHistoryUtilities.CreateRunHistoryEntry))]
public static class SuppressRunHistoryForSnapshotReplayPatch
{
    public static bool Prefix()
    {
        return !SnapshotReplayManager.IsSnapshotReplayActive;
    }
}

[HarmonyPatch(typeof(SaveManager), nameof(SaveManager.UpdateProgressWithRunData))]
public static class SuppressProgressForSnapshotReplayPatch
{
    public static bool Prefix()
    {
        return !SnapshotReplayManager.IsSnapshotReplayActive;
    }
}

[HarmonyPatch(typeof(AchievementsHelper), nameof(AchievementsHelper.AfterRunEnded))]
public static class SuppressAchievementsForSnapshotReplayPatch
{
    public static bool Prefix()
    {
        return !SnapshotReplayManager.IsSnapshotReplayActive;
    }
}

[HarmonyPatch(typeof(MetricUtilities), nameof(MetricUtilities.UploadRunMetrics), typeof(SerializableRun), typeof(bool), typeof(ulong))]
public static class SuppressMetricsForSnapshotReplayPatch
{
    public static bool Prefix()
    {
        return !SnapshotReplayManager.IsSnapshotReplayActive;
    }
}

[HarmonyPatch(typeof(DailyRunUtility), nameof(DailyRunUtility.UploadScore), typeof(DateTimeOffset), typeof(int), typeof(List<SerializablePlayer>))]
public static class SuppressDailyUploadForSnapshotReplayPatch
{
    public static bool Prefix(ref Task __result)
    {
        if (!SnapshotReplayManager.IsSnapshotReplayActive)
        {
            return true;
        }

        __result = Task.CompletedTask;
        return false;
    }
}

[HarmonyPatch(typeof(NSettingsScreen), "_Ready")]
public static class SettingsSnapshotRestoreButtonPatch
{
    public static void Postfix(NSettingsScreen __instance)
    {
        try
        {
            SnapshotSettingsUi.Attach(__instance);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"Failed to attach retryAnywhere settings UI: {ex}");
        }
    }
}

[HarmonyPatch(typeof(NRunHistory), "DisplayRun")]
public static class RunHistoryDisplayPatch
{
    public static void Postfix(NRunHistory __instance, RunHistory history)
    {
        try
        {
            RunHistorySnapshotUi.Attach(__instance, history);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"Failed to attach retryAnywhere run history UI: {ex}");
        }
    }
}

[HarmonyPatch(typeof(NMapPointHistoryEntry), "_Ready")]
public static class MapPointHistoryEntryReadyPatch
{
    public static void Postfix(NMapPointHistoryEntry __instance)
    {
        try
        {
            RunHistorySnapshotUi.AttachEntry(__instance);
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"Failed to attach retryAnywhere map history entry: {ex}");
        }
    }
}

[HarmonyPatch(typeof(NGameOverContinueButton), "OnPress")]
public static class GameOverContinueButtonPatch
{
    public static bool Prefix()
    {
        if (!SnapshotReplayManager.IsSnapshotReplayActive)
        {
            return true;
        }

        SnapshotReplayManager.EndSnapshotReplayAndRestoreOriginal();
        return false;
    }
}

[HarmonyPatch(typeof(NReturnToMainMenuButton), "OnPress")]
public static class ReturnToMainMenuButtonPatch
{
    public static bool Prefix()
    {
        if (!SnapshotReplayManager.IsSnapshotReplayActive)
        {
            return true;
        }

        SnapshotReplayManager.EndSnapshotReplayAndRestoreOriginal();
        return false;
    }
}
