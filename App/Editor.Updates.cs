using System.Windows;
using VideoNR.Services;

namespace VideoNR;

public partial class Editor
{
    private UpdateWindow? updates;
    internal UpdateService? UpdateSource { get; init; }

    private void CheckUpdatesClick(object sender, RoutedEventArgs e)
    {
        if (updates != null)
        {
            if (updates.WindowState == WindowState.Minimized) updates.WindowState = WindowState.Normal;
            updates.Activate();
            return;
        }
        updates = new UpdateWindow(this, UpdateSource ?? new UpdateService());
        updates.Closed += (_, _) => updates = null;
        updates.Show();
    }

    internal bool TryInstall(VerifiedInstaller installer)
    {
        if (busy || closePending || Application.Current is not App app) return false;
        app.PendingInstaller = installer;
        try
        {
            // Use normal closing, including the unsaved-project dialog and its Cancel action.
            Close();
            return !IsVisible;
        }
        finally
        {
            if (IsVisible) app.PendingInstaller = null;
        }
    }
}
