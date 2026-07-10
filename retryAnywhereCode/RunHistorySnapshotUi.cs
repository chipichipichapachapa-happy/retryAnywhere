using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Helpers;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.RunHistoryScreen;
using MegaCrit.Sts2.Core.Runs;

namespace retryAnywhere.retryAnywhereCode;

public static class RunHistorySnapshotUi
{
    private static bool PopupActive;

    public static void Attach(NRunHistory screen, RunHistory history)
    {
        ApplyEntryState(screen, history);
    }

    public static void AttachEntry(NMapPointHistoryEntry entry)
    {
        entry.Connect(NClickableControl.SignalName.Released, Callable.From<NClickableControl>(_ => OnEntryReleased(entry)));
    }

    private static void ApplyEntryState(NRunHistory screen, RunHistory history)
    {
        foreach (NMapPointHistoryEntry entry in EnumerateEntries(screen))
        {
            entry.Modulate = Colors.White;
            entry.MouseFilter = Control.MouseFilterEnum.Stop;
        }
    }

    private static void OnEntryReleased(NMapPointHistoryEntry entry)
    {
        TaskHelper.RunSafely(OnEntryReleasedAsync(entry));
    }

    private static async Task OnEntryReleasedAsync(NMapPointHistoryEntry entry)
    {
        NRunHistory? screen = FindAncestor<NRunHistory>(entry);
        if (screen == null || PopupActive)
        {
            return;
        }

        RunHistory? history = AccessTools.Field(typeof(NRunHistory), "_history")?.GetValue(screen) as RunHistory;
        if (history == null)
        {
            return;
        }

        (int actIndex, int mapPointIndex)? key = SnapshotStore.GetActAndIndexForFloor(history, entry.FloorNum);
        if (!key.HasValue)
        {
            await ShowNoSnapshotMessage();
            return;
        }

        SnapshotMetadata? snapshot = SnapshotStore.FindSnapshot(history.StartTime, key.Value.actIndex, key.Value.mapPointIndex);
        if (snapshot == null)
        {
            await ShowNoSnapshotMessage();
            return;
        }

        await ShowRestoreConfirmation(snapshot);
    }

    private static async Task ShowRestoreConfirmation(SnapshotMetadata snapshot)
    {
        if (PopupActive)
        {
            return;
        }

        PopupActive = true;
        try
        {
            string body = SaveManagerHasCurrentRun()
                ? "restore_snapshot.body_with_backup"
                : "restore_snapshot.body";
            bool confirmed = await SnapshotPopupUi.ShowConfirmation("restore_snapshot.header", body);
            if (confirmed)
            {
                await SnapshotReplayManager.RestoreSnapshotAndStartRunAsync(snapshot);
            }
        }
        finally
        {
            PopupActive = false;
        }
    }

    private static async Task ShowNoSnapshotMessage()
    {
        if (PopupActive)
        {
            return;
        }

        PopupActive = true;
        try
        {
            await SnapshotPopupUi.ShowMessage(
                "restore_snapshot.no_snapshot_header",
                "restore_snapshot.no_snapshot_body");
        }
        finally
        {
            PopupActive = false;
        }
    }

    private static bool SaveManagerHasCurrentRun()
    {
        try
        {
            return MegaCrit.Sts2.Core.Saves.SaveManager.Instance.HasRunSave;
        }
        catch
        {
            return File.Exists(SnapshotStore.CurrentRunPath);
        }
    }

    private static IEnumerable<NMapPointHistoryEntry> EnumerateEntries(Node root)
    {
        foreach (Node child in root.GetChildren())
        {
            if (child is NMapPointHistoryEntry entry)
            {
                yield return entry;
            }

            foreach (NMapPointHistoryEntry nested in EnumerateEntries(child))
            {
                yield return nested;
            }
        }
    }

    private static T? FindAncestor<T>(Node node) where T : Node
    {
        Node? current = node.GetParent();
        while (current != null)
        {
            if (current is T match)
            {
                return match;
            }

            current = current.GetParent();
        }

        return null;
    }
}
