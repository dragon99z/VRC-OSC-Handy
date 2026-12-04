using System.Windows;
using System.Windows.Input;
using VRC_OSC_Handy.Func;

namespace VRC_OSC_Handy
{
    // Opened by the gear button next to minimize (MainWindow.Settings.cs).
    // Values live in MainWindow.config.General and are saved with the rest of config.json.
    public partial class SettingsWindow : Window
    {
        private readonly MainWindow main;

        public SettingsWindow(MainWindow owner)
        {
            main = owner;
            Owner = owner; // centered on, and closed with, the main window
            InitializeComponent();
            Icon = owner.Icon;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            AutoUpdate.IsChecked = MainWindow.config.General.AutoUpdate;
            Particles.IsChecked = MainWindow.config.General.Particles;
            VersionText.Text = $"Version {AppUpdater.CurrentVersion.ToString(3)}"
                + (AppUpdater.IsInstalled ? "" : " (not installed with setup: no auto update)");
            AutoUpdate.Focus();
        }

        private void AutoUpdate_Click(object sender, RoutedEventArgs e)
        {
            MainWindow.config.General.AutoUpdate = AutoUpdate.IsChecked == true;
        }

        private void Particles_Click(object sender, RoutedEventArgs e)
        {
            MainWindow.config.General.Particles = Particles.IsChecked == true;
            main.SetParticles(MainWindow.config.General.Particles);
        }

        private void Window_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                Close();
                e.Handled = true;
            }
        }

        private void DragWindow(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left) // DragMove throws for any other button
                DragMove();
        }

        private void WindowClose(object sender, RoutedEventArgs e) => Close();

        private void Minimize(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    }
}
