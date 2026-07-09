using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;

namespace retryAnywhere.retryAnywhereCode;

public static class SnapshotPopupUi
{
    private const string OkKey = "restore_snapshot.ok";

    public static Task<bool> ShowConfirmation(
        string headerKey,
        string bodyKey,
        string yesKey = "restore_snapshot.restore",
        string noKey = "restore_snapshot.cancel")
    {
        NGenericPopup? popup = NGenericPopup.Create();
        if (popup == null || NModalContainer.Instance == null)
        {
            return Task.FromResult(false);
        }

        NModalContainer.Instance.Add(popup);
        NVerticalPopup? verticalPopup = popup.GetNodeOrNull<NVerticalPopup>("VerticalPopup");
        if (verticalPopup == null)
        {
            popup.QueueFree();
            return Task.FromResult(false);
        }

        TaskCompletionSource<bool> confirmation = new();
        verticalPopup.SetText(SnapshotLocalization.Get(headerKey), SnapshotLocalization.Get(bodyKey));
        verticalPopup.YesButton.SetText(SnapshotLocalization.Get(yesKey));
        verticalPopup.NoButton.SetText(SnapshotLocalization.Get(noKey));

        bool completed = false;
        void Complete(bool result)
        {
            if (completed)
            {
                return;
            }

            completed = true;
            confirmation.TrySetResult(result);
            if (NModalContainer.Instance != null)
            {
                NModalContainer.Instance.Clear();
            }
            else
            {
                popup.QueueFree();
            }
        }

        verticalPopup.YesButton.Released += _ => Complete(true);
        verticalPopup.NoButton.Released += _ => Complete(false);
        popup.TreeExited += () =>
        {
            if (!completed)
            {
                confirmation.TrySetResult(false);
            }
        };
        return confirmation.Task;
    }

    public static Task ShowMessage(
        string headerKey,
        string bodyKey,
        string okKey = OkKey)
    {
        NGenericPopup? popup = NGenericPopup.Create();
        if (popup == null || NModalContainer.Instance == null)
        {
            return Task.CompletedTask;
        }

        NModalContainer.Instance.Add(popup);
        NVerticalPopup? verticalPopup = popup.GetNodeOrNull<NVerticalPopup>("VerticalPopup");
        if (verticalPopup == null)
        {
            popup.QueueFree();
            return Task.CompletedTask;
        }

        TaskCompletionSource confirmation = new();
        verticalPopup.SetText(SnapshotLocalization.Get(headerKey), SnapshotLocalization.Get(bodyKey));
        verticalPopup.YesButton.SetText(SnapshotLocalization.Get(okKey));
        verticalPopup.HideNoButton();

        bool completed = false;
        void Complete()
        {
            if (completed)
            {
                return;
            }

            completed = true;
            confirmation.TrySetResult();
            if (NModalContainer.Instance != null)
            {
                NModalContainer.Instance.Clear();
            }
            else
            {
                popup.QueueFree();
            }
        }

        verticalPopup.YesButton.Released += _ => Complete();
        popup.TreeExited += () =>
        {
            if (!completed)
            {
                confirmation.TrySetResult();
            }
        };
        return confirmation.Task;
    }
}
