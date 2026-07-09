using Godot;
using BaseLib.Config.UI;
using MegaCrit.Sts2.Core.Helpers;

namespace retryAnywhere.retryAnywhereCode;

public static class SnapshotSettingsUi
{
    private const string ButtonName = "RetryAnywhereEndSnapshotReplayButton";

    public static void Attach(Control screen)
    {
        NConfigButton button = screen.GetNodeOrNull<NConfigButton>(ButtonName) ?? CreateButton(screen);
        button.Visible = SnapshotReplayManager.IsSnapshotReplayActive;
    }

    private static NConfigButton CreateButton(Control screen)
    {
        NConfigButton button = new()
        {
            Name = ButtonName,
            CustomMinimumSize = new Vector2(460f, 62f),
            Position = new Vector2(60f, 60f),
            ZIndex = 100
        };
        button.Initialize("End snapshot replay and restore original", ShowConfirm);
        screen.AddChild(button);
        return button;
    }

    private static void ShowConfirm()
    {
        TaskHelper.RunSafely(ShowConfirmAsync());
    }

    private static async Task ShowConfirmAsync()
    {
        bool confirmed = await SnapshotPopupUi.ShowConfirmation(
            "restore_snapshot.end_snapshot_replay_header",
            "restore_snapshot.end_snapshot_replay_body");
        if (confirmed)
        {
            SnapshotReplayManager.EndSnapshotReplayAndRestoreOriginal();
        }
    }
}
