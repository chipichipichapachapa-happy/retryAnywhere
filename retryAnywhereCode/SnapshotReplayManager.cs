using Godot;
using MegaCrit.Sts2.Core.Nodes;

namespace retryAnywhere.retryAnywhereCode;

public static class SnapshotReplayManager
{
    public static bool IsSnapshotReplayActive => SnapshotStore.LoadReplayState()?.Active == true;

    public static void RestoreSnapshotAndRefreshMenu(SnapshotMetadata snapshot)
    {
        SnapshotStore.RestoreSnapshotToCurrentRun(snapshot);
        RefreshMainMenu();
    }

    public static void EndSnapshotReplayAndRestoreOriginal()
    {
        SnapshotStore.RestoreOriginalFromActiveReplay();
        RefreshMainMenu();
    }

    private static void RefreshMainMenu()
    {
        try
        {
            NGame.Instance?.MainMenu?.RefreshButtons();
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"Could not refresh main menu after snapshot operation: {ex}");
        }
    }
}
