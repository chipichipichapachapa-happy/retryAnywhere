using Godot;
using BaseLib.Config.UI;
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
    private const string ButtonName = "RetryAnywhereSnapshotButton";
    private static readonly HashSet<NRunHistory> SelectionModeScreens = [];

    public static void Attach(NRunHistory screen, RunHistory history)
    {
        NConfigButton button = GetOrCreateButton(screen);
        UpdateButtonText(button, screen);
        ApplyEntryState(screen, history);
    }

    public static void AttachEntry(NMapPointHistoryEntry entry)
    {
        entry.Connect(NClickableControl.SignalName.Released, Callable.From<NClickableControl>(_ => OnEntryReleased(entry)));
    }

    private static NConfigButton GetOrCreateButton(NRunHistory screen)
    {
        NConfigButton? existing = screen.GetNodeOrNull<NConfigButton>(ButtonName);
        if (existing != null)
        {
            return existing;
        }

        NConfigButton button = new()
        {
            Name = ButtonName,
            CustomMinimumSize = new Vector2(300f, 62f),
            AnchorLeft = 1f,
            AnchorRight = 1f,
            AnchorTop = 1f,
            AnchorBottom = 1f,
            OffsetLeft = -340f,
            OffsetRight = -40f,
            OffsetTop = -190f,
            OffsetBottom = -128f,
            ZIndex = 100
        };
        button.Initialize("select snapshot", () => ToggleSelectionMode(screen));
        SetButtonText(button, screen);
        screen.AddChild(button);
        return button;
    }

    private static void ToggleSelectionMode(NRunHistory screen)
    {
        RunHistory? history = AccessTools.Field(typeof(NRunHistory), "_history")?.GetValue(screen) as RunHistory;
        if (history == null)
        {
            return;
        }

        if (!SelectionModeScreens.Add(screen))
        {
            SelectionModeScreens.Remove(screen);
        }

        NConfigButton button = GetOrCreateButton(screen);
        UpdateButtonText(button, screen);
        ApplyEntryState(screen, history);
    }

    private static void UpdateButtonText(NConfigButton button, NRunHistory screen)
    {
        SetButtonText(button, screen);
    }

    private static void SetButtonText(NConfigButton button, NRunHistory screen)
    {
        bool selecting = SelectionModeScreens.Contains(screen);
        Label? label = button.GetNodeOrNull<Label>("Label");
        if (label != null)
        {
            label.Text = selecting ? "cancel" : "select snapshot";
        }

        button.SetColor(Color.FromHtml(selecting ? "#9f2f2f" : NConfigButton.DefaultColor));
    }

    private static void ApplyEntryState(NRunHistory screen, RunHistory history)
    {
        bool selecting = SelectionModeScreens.Contains(screen);
        foreach (NMapPointHistoryEntry entry in EnumerateEntries(screen))
        {
            (int actIndex, int mapPointIndex)? key = SnapshotStore.GetActAndIndexForFloor(history, entry.FloorNum);
            bool hasSnapshot = key.HasValue && SnapshotStore.HasSnapshot(history.StartTime, key.Value.actIndex, key.Value.mapPointIndex);
            entry.Modulate = selecting && !hasSnapshot ? new Color(0.35f, 0.35f, 0.35f, 0.45f) : Colors.White;
            entry.MouseFilter = selecting && !hasSnapshot ? Control.MouseFilterEnum.Ignore : Control.MouseFilterEnum.Stop;
        }
    }

    private static void OnEntryReleased(NMapPointHistoryEntry entry)
    {
        NRunHistory? screen = FindAncestor<NRunHistory>(entry);
        if (screen == null || !SelectionModeScreens.Contains(screen))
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
            return;
        }

        SnapshotMetadata? snapshot = SnapshotStore.FindSnapshot(history.StartTime, key.Value.actIndex, key.Value.mapPointIndex);
        if (snapshot == null)
        {
            return;
        }

        ShowRestoreConfirmation(screen, snapshot);
    }

    private static void ShowRestoreConfirmation(NRunHistory screen, SnapshotMetadata snapshot)
    {
        TaskHelper.RunSafely(ShowRestoreConfirmationAsync(screen, snapshot));
    }

    private static async Task ShowRestoreConfirmationAsync(NRunHistory screen, SnapshotMetadata snapshot)
    {
        string body = SaveManagerHasCurrentRun()
            ? "restore_snapshot.body_with_backup"
            : "restore_snapshot.body";
        bool confirmed = await SnapshotPopupUi.ShowConfirmation("restore_snapshot.header", body);
        if (confirmed)
        {
            SnapshotReplayManager.RestoreSnapshotAndRefreshMenu(snapshot);
            SelectionModeScreens.Remove(screen);
            UpdateButtonText(GetOrCreateButton(screen), screen);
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
