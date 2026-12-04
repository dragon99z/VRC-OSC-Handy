using System.Windows;
using System.Windows.Media;

namespace VRC_OSC_Handy
{
    // The gear button next to minimize and the particle toggle SettingsWindow calls.
    public partial class MainWindow
    {
        private SettingsWindow settingsWindow;

        private void OpenSettings(object sender, RoutedEventArgs e)
        {
            if (settingsWindow != null) // already open: bring it back instead of opening a second one
            {
                if (settingsWindow.WindowState == WindowState.Minimized)
                    settingsWindow.WindowState = WindowState.Normal;
                settingsWindow.Activate();
                return;
            }
            settingsWindow = new SettingsWindow(this);
            settingsWindow.Closed += (_, _) =>
            {
                settingsWindow = null;
                SettingsButton.Focus();
            };
            settingsWindow.Show();
        }

        // Off = hidden and no per-frame work; on again resumes where they stopped.
        internal void SetParticles(bool on)
        {
            CompositionTarget.Rendering -= CompositionTarget_Rendering; // never subscribe twice
            if (on)
                CompositionTarget.Rendering += CompositionTarget_Rendering;
            var visibility = on ? Visibility.Visible : Visibility.Collapsed;
            cvs_particleContainer.Visibility = visibility;
            grid_lineContainer.Visibility = visibility;
        }
    }
}
