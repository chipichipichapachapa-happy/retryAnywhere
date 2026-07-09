using Godot;

namespace retryAnywhere.retryAnywhereCode;

public static class SnapshotSettingsUi
{
    private const string ButtonName = "RetryAnywhereEndSnapshotReplayButton";

    public static void Attach(Control screen)
    {
        Button button = screen.GetNodeOrNull<Button>(ButtonName) ?? CreateButton(screen);
        button.Visible = SnapshotReplayManager.IsSnapshotReplayActive;
    }

    private static Button CreateButton(Control screen)
    {
        Button button = new()
        {
            Name = ButtonName,
            Text = "End snapshot replay and restore original",
            CustomMinimumSize = new Vector2(420f, 46f),
            Position = new Vector2(60f, 60f),
            ZIndex = 100
        };
        button.Pressed += () => ShowConfirm(screen);
        screen.AddChild(button);
        return button;
    }

    private static void ShowConfirm(Control owner)
    {
        ConfirmationDialog dialog = new()
        {
            Title = "End snapshot replay",
            DialogText = "Restore the run that was active before this snapshot replay?",
            OkButtonText = "Restore",
            CancelButtonText = "Cancel",
            Exclusive = true
        };
        dialog.Confirmed += SnapshotReplayManager.EndSnapshotReplayAndRestoreOriginal;
        owner.AddChild(dialog);
        dialog.PopupCentered();
    }
}
