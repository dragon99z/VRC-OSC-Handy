using AtgDev.Voicemeeter;
using AtgDev.Voicemeeter.Utils;
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VRC_OSC_Handy.Logger;

namespace VRC_OSC_Handy.VoiceMeeter
{
    public class RemoteControle
    {

        RemoteApiWrapper vmrApi;
        public int type;

        /*
         * voicemeeter types
         * 1 = Standard
         * 2 = Banana
         * 3 = Potato
        */

        CancellationTokenSource updateToken = new CancellationTokenSource();
        CancellationToken ct;

        // Guards against double-Logout (harmless but avoids a second native call)
        // and lets multiple exit paths race to clean up safely.
        private int _loggedOut = 0;

        // The Remote API is called from the UI, polling and OSC threads; one call at a time,
        // and none after Logout. Never hold it across Dispatcher.Invoke (the UI thread takes it too).
        private readonly object apiLock = new object();

        // Raised on the polling thread after VoiceMeeter reported a change (and once at startup).
        public event Action ParametersChanged;

        public RemoteControle()
        {
            ct = updateToken.Token;

            vmrApi = new RemoteApiWrapper(PathHelper.GetDllPath());
            vmrApi.Login();
            vmrApi.GetVoicemeeterType(out type);
            Task.Run(() => UpdateParams(vmrApi), updateToken.Token);

            // Best-effort safety net: release the VoiceMeeter Remote API slot on any
            // "normal" process exit path that might not go through MainWindow's
            // Closing handler (Environment.Exit, Windows logoff/shutdown, a
            // console-style termination request). This does NOT help if the process
            // is hard-killed (Task Manager "End Process"/taskkill /F, a native crash,
            // or a power loss) - at that point the OS tears the process down without
            // running any more managed code, so nothing in-process can call Logout().
            // VoiceMeeter itself must be restarted to reclaim a slot leaked that way.
            AppDomain.CurrentDomain.ProcessExit += (s, e) => LogOut();
            Microsoft.Win32.SystemEvents.SessionEnding += (s, e) => LogOut();
        }


        public void UpdateParams(RemoteApiWrapper remoteApi)
        {
            bool firstPass = true;
            while (!ct.IsCancellationRequested)
            {
                bool dirty;
                lock (apiLock)
                {
                    if (_loggedOut != 0)
                        break;
                    // 1 = something changed since the last call; skip the UI pass otherwise.
                    dirty = remoteApi.IsParametersDirty() == 1;
                    vmrApi.GetVoicemeeterType(out type);
                }
                try
                {
                if ((dirty || firstPass) && Application.Current != null)
                    Application.Current.Dispatcher.Invoke((Action)delegate
                    {
                        if (!ct.IsCancellationRequested && Application.Current.MainWindow != null)
                        {
                            MainWindow mainWindow = (MainWindow)Application.Current.MainWindow;

                            // Every VoiceMeeter control refreshes itself from its own Uid, so a
                            // single pass over the panel's children is enough - no need to sort
                            // them into three lists first and loop three times.
                            foreach (UIElement child in mainWindow.VM_Controller.Children)
                            {
                                switch (child)
                                {
                                    case Button button:
                                        MainWindow.SetVmButtonState(button, getBoolParameter(button.Uid));
                                        break;

                                    case Slider slider:
                                        slider.ValueChanged -= mainWindow.vmValueChange;
                                        slider.Value = getParameter(slider.Uid);
                                        slider.ValueChanged += mainWindow.vmValueChange;
                                        break;

                                    case TextBlock gainValueLabel when gainValueLabel.Uid.Contains(".Gain_Value"):
                                        string gainUid = gainValueLabel.Uid.Replace("_Value", "");
                                        gainValueLabel.Text = Math.Round(getParameter(gainUid), 2).ToString();
                                        break;
                                }
                            }
                        }


                    });
                }
                catch (Exception ex) // one bad pass must not end the loop for the rest of the session
                {
                    DebugLogger.LogWarning($"VoiceMeeter UI refresh failed: {ex.Message}");
                }
                if (dirty || firstPass)
                    ParametersChanged?.Invoke();
                firstPass = false;
                Thread.Sleep(50);
            }

        }

        public void toggleParameter(string parameter)
        {
            lock (apiLock) // get + set as one step, so a UI toggle and an OSC set can't interleave
            {
                if (_loggedOut != 0)
                    return;
                vmrApi.GetParameter(parameter, out float val);
                if (val == 0)
                {
                    vmrApi.SetParameter(parameter, 1);
                }
                else if (val == 1)
                {
                    vmrApi.SetParameter(parameter, 0);
                }
            }
        }

        public void toggleBoolParameter(string parameter, bool val) => changeParameter(parameter, val ? 1 : 0);

        public void changeParameter(string parameter, float val)
        {
            lock (apiLock)
            {
                if (_loggedOut == 0)
                    vmrApi.SetParameter(parameter, val);
            }
        }

        public float getParameter(string parameter)
        {
            lock (apiLock)
            {
                if (_loggedOut != 0)
                    return 0;
                vmrApi.GetParameter(parameter, out float val);
                return val;
            }
        }

        public string getStringParameter(string parameter)
        {
            lock (apiLock)
                return _loggedOut != 0 ? "" : vmrApi.GetParameterString(parameter);
        }

        public bool getBoolParameter(string parameter) => getParameter(parameter) >= 0.5;

        public void LogOut()
        {
            // Idempotent: ProcessExit, SessionEnding, and the normal Window_Closing
            // path can all race to call this during shutdown.
            if (Interlocked.Exchange(ref _loggedOut, 1) != 0)
                return;

            updateToken.Cancel();
            try
            {
                lock (apiLock) // waits for a native call still in progress on another thread
                    vmrApi.Logout();
            }
            catch (Exception ex)
            {
                // Don't let a logout failure block the rest of app shutdown.
                DebugLogger.LogError("VoiceMeeter Logout failed", ex);
            }
        }

    }
}
