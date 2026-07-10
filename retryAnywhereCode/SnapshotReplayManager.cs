using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;

namespace retryAnywhere.retryAnywhereCode;

public static class SnapshotReplayManager
{
    public static bool IsSnapshotReplayActive => SnapshotStore.LoadReplayState()?.Active == true;

    public static void RestoreSnapshotAndRefreshMenu(SnapshotMetadata snapshot)
    {
        SnapshotStore.RestoreSnapshotToCurrentRun(snapshot);
        RefreshMainMenu();
    }

    public static async Task RestoreSnapshotAndStartRunAsync(SnapshotMetadata snapshot)
    {
        SnapshotStore.RestoreSnapshotToCurrentRun(snapshot);

        NMainMenu? mainMenu = RefreshMainMenu();
        if (mainMenu == null)
        {
            MainFile.Logger.Warn("Could not start restored snapshot automatically because the main menu was not available.");
            return;
        }

        try
        {
            Task? continueTask = AccessTools.Method(typeof(NMainMenu), "OnContinueButtonPressedAsync")?.Invoke(mainMenu, null) as Task;
            if (continueTask == null)
            {
                MainFile.Logger.Warn("Could not start restored snapshot automatically because the continue handler was not found.");
                RefreshMainMenu();
                return;
            }

            await continueTask;
        }
        catch (Exception ex)
        {
            MainFile.Logger.Error($"Failed to start restored snapshot automatically: {ex}");
            RefreshMainMenu();
        }
    }

    public static void EndSnapshotReplayAndRestoreOriginal()
    {
        SnapshotStore.RestoreOriginalFromActiveReplay();
        RefreshMainMenu();
    }

    private static NMainMenu? RefreshMainMenu()
    {
        try
        {
            NMainMenu? mainMenu = NGame.Instance?.MainMenu;
            mainMenu?.RefreshButtons();
            return mainMenu;
        }
        catch (Exception ex)
        {
            MainFile.Logger.Warn($"Could not refresh main menu after snapshot operation: {ex}");
            return null;
        }
    }
}
