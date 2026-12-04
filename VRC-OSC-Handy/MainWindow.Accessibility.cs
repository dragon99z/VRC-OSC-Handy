using System.ComponentModel;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace VRC_OSC_Handy
{
    // Screen-reader support that isn't plain XAML. Names, access keys and the focus
    // outline live in MainWindow.xaml; VM button On/Off in SetVmButtonState.
    public partial class MainWindow
    {
        // The STT status and current avatar change from background threads. In WPF,
        // LiveSetting="Polite" alone announces nothing: the LiveRegionChanged event
        // has to be raised, so raise it on every Text change (always on the UI thread).
        private void AnnounceStatusChanges()
        {
            var text = DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));
            foreach (TextBlock status in new[] { STTRunning, CurrentAvatar })
                text.AddValueChanged(status, (sender, _) =>
                    UIElementAutomationPeer.CreatePeerForElement((TextBlock)sender)
                        ?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged));
        }
    }
}
