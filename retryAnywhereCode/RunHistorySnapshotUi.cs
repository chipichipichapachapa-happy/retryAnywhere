using Godot;
using HarmonyLib;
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
    private static readonly HashSet<NRunHistory> ButtonConnectedScreens = [];

    public static void Attach(NRunHistory screen, RunHistory history)
    {
        Button button = GetOrCreateButton(screen);
        button.Text = SelectionModeScreens.Contains(screen) ? "Cancel Snapshot Select" : "Retry from Snapshot";
        if (ButtonConnectedScreens.Add(screen))
        {
            button.Pressed += () => ToggleSelectionMode(screen);
        }
        ApplyEntryState(screen, history);
    }

    public static void AttachEntry(NMapPointHistoryEntry entry)
    {
        entry.Connect(NClickableControl.SignalName.Released, Callable.From<NClickableControl>(_ => OnEntryReleased(entry)));
    }

    private static Button GetOrCreateButton(NRunHistory screen)
    {
        Button? existing = screen.GetNodeOrNull<Button>(ButtonName);
        if (existing != null)
        {
            return existing;
        }

        Button button = new()
        {
            Name = ButtonName,
            Text = "Retry from Snapshot",
            CustomMinimumSize = new Vector2(260f, 42f),
            Position = new Vector2(36f, 36f),
            ZIndex = 100
        };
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

        Button button = GetOrCreateButton(screen);
        button.Text = SelectionModeScreens.Contains(screen) ? "Cancel Snapshot Select" : "Retry from Snapshot";
        ApplyEntryState(screen, history);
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
        ConfirmationDialog dialog = new()
        {
            Title = "Restore snapshot",
            DialogText = SaveManagerHasCurrentRun()
                ? "Back up the current run save and restore this snapshot as Continue?"
                : "Restore this snapshot as Continue?",
            OkButtonText = "Restore",
            CancelButtonText = "Cancel",
            Exclusive = true
        };
        dialog.Confirmed += () =>
        {
            SnapshotReplayManager.RestoreSnapshotAndRefreshMenu(snapshot);
            SelectionModeScreens.Remove(screen);
            GetOrCreateButton(screen).Text = "Retry from Snapshot";
        };
        screen.AddChild(dialog);
        dialog.PopupCentered();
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
