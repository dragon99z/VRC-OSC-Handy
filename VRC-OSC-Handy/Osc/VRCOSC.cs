using BuildSoft.VRChat.Osc;
using BuildSoft.VRChat.Osc.Avatar;
using BuildSoft.VRChat.Osc.Chatbox;
using SpotifyAPI.Web;
using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using VRC_OSC_Handy.Logger;
using VRC_OSC_Handy.NAudio;
using VRC_OSC_Handy.Update;
using VRC_OSC_Handy.VoiceMeeter;

namespace VRC_OSC_Handy.Osc
{
    internal class VRCOSC
    {
        OscAvatarConfig avatarConfig = null;
        readonly object attachLock = new object();

        CancellationTokenSource ChatToken = new CancellationTokenSource();
        CancellationToken chat_ct;

        bool song;
        bool progress;
        bool time;
        bool stt;

        // Latest Whisper transcript, written by MicrophoneCapture's thread.
        public static volatile string msgSst;

        public async void Run(RemoteControle remoteControle)
        {
            chat_ct = ChatToken.Token;
            // Changes made in VoiceMeeter or in this app's UI must reach the avatar too.
            if (remoteControle != null)
                remoteControle.ParametersChanged += () =>
                {
                    try { SyncParameter(remoteControle); }
                    catch (Exception ex) { DebugLogger.LogWarning($"Avatar sync failed: {ex.Message}"); }
                };
            _ = Task.Run(() => UpdateChat(), ChatToken.Token);

            // Every "Handy/..." avatar parameter change lands here. The parameter's OSC
            // path after "Handy/" tells us which of three unrelated things changed - a
            // VoiceMeeter strip control, a Spotify control, or a misc "Other" control.
            // This runs on the OSC receive thread: any exception escaping it would end
            // the process, so everything is caught and logged.
            OscAvatarParameterChangedEventHandler handler = (parameter, e) =>
            {
                if (!parameter.Name.StartsWith("Handy/"))
                    return;

                try
                {
                    DebugLogger.Log($"{parameter.Name}: {e.OldValue} => {e.NewValue}");

                    string[] param = parameter.Name.Substring(6).Split('/');

                    if (parameter.Name.Contains("Strip") && remoteControle != null && remoteControle.type > 0)
                        HandleStripParameter(remoteControle, param, e.NewValue);
                    else if (param[0].Equals("Spotify"))
                        HandleSpotifyParameter(param[1], e.NewValue);
                    else if (param[0].Equals("Other"))
                        HandleOtherParameter(param[1], e.NewValue);
                }
                catch (Exception ex)
                {
                    DebugLogger.LogError($"Handling avatar parameter {parameter.Name} failed", ex);
                }
            };

            void Attach(OscAvatarConfig config)
            {
                // Startup (UI thread) and AvatarChanged (OSC thread) can attach at once; without the
                // lock the handler could stay on two configs and run every parameter twice.
                // Only the swap is locked: the Invoke below must not run under it.
                lock (attachLock)
                {
                    if (avatarConfig != null)
                        avatarConfig.Parameters.ParameterChanged -= handler;
                    avatarConfig = config;
                    avatarConfig.Parameters.ParameterChanged += handler;
                }

                lock (syncLock)
                    lastSent.Clear(); // new avatar: resend everything
                SyncParameter(remoteControle);
                DebugLogger.Log($"Avatar: {avatarConfig.Name}");
                Application.Current?.Dispatcher.Invoke((Action)delegate
                {
                    MainWindow mainWindow = (MainWindow)Application.Current.MainWindow;
                    mainWindow.CurrentAvatar.Text = config.Name;
                    mainWindow.CurrentAvatar.Foreground = new SolidColorBrush(Colors.Lime);
                });
            }

            OscAvatarUtility.AvatarChanged += (sender, e) =>
            {
                try
                {
                    var config = OscAvatarConfig.CreateAtCurrent();
                    if (config == null)
                    {
                        DebugLogger.LogWarning("Avatar changed, but its OSC config isn't available yet.");
                        return;
                    }
                    Attach(config);
                }
                catch (Exception ex)
                {
                    DebugLogger.LogError("Handling avatar change failed", ex);
                }
            };

            try
            {
                // The avatar already loaded at startup never raises AvatarChanged, so attach to it here.
                Attach(OscAvatarConfig.CreateAtCurrent() ?? await OscAvatarConfig.WaitAndCreateAtCurrentAsync());
            }
            catch (Exception ex)
            {
                DebugLogger.LogError("Loading the current avatar failed", ex);
            }
        }

        private void HandleStripParameter(RemoteControle remoteControle, string[] param, object newValue)
        {
            string stripPath = AddSquareBrackets(param[0]);
            string paramName = param[1];
            string fullParam = $"{stripPath}.{paramName}";

            // Skip values VoiceMeeter already has: that's our own SyncParameter echoing back.
            if (paramName.Equals("Gain"))
            {
                float gain = TranslateValue(Convert.ToSingle(newValue));
                if (Math.Abs(remoteControle.getParameter(fullParam) - gain) > 0.05f)
                    remoteControle.changeParameter(fullParam, gain);
            }
            else
            {
                bool on = Convert.ToBoolean(newValue);
                if (remoteControle.getBoolParameter(fullParam) != on)
                    remoteControle.toggleBoolParameter(fullParam, on);
            }
        }

        private void HandleSpotifyParameter(string paramName, object newValue)
        {
            bool on = Convert.ToBoolean(newValue);
            var track = updateSpotify.track;

            switch (paramName)
            {
                case "Next":
                    if (on && track != null && track.IsPlaying)
                        MainWindow.RunSpotifyCommand(s => s.Player.SkipNext());
                    break;
                case "Last":
                    if (on && track != null && track.IsPlaying)
                        MainWindow.RunSpotifyCommand(s => s.Player.SkipPrevious());
                    break;
                case "PlayPause":
                    if (track == null)
                        break;
                    if (!track.IsPlaying && on)
                        MainWindow.RunSpotifyCommand(s => s.Player.ResumePlayback());
                    else if (track.IsPlaying && !on)
                        MainWindow.RunSpotifyCommand(s => s.Player.PausePlayback());
                    break;
                case "Song":
                    song = on;
                    break;
                case "ProgressBar":
                    progress = on;
                    break;
            }
        }

        private void HandleOtherParameter(string paramName, object newValue)
        {
            switch (paramName)
            {
                case "Time":
                    time = Convert.ToBoolean(newValue);
                    break;

                case "STT":
                    bool enableStt = Convert.ToBoolean(newValue);
                    // Set before the early-out: STT may already be running from the UI button.
                    stt = enableStt;
                    var wisper = MainWindow.wisper;
                    if (wisper.isRunning == enableStt)
                        break;

                    if (enableStt)
                        wisper.start(MainWindow.modelPath, MicrophoneCapture.LANGUAGES.Keys.ElementAt(MainWindow.config.STT.Language), MainWindow.config.STT.Translate);
                    else
                        wisper.stop();
                    break;
            }
        }

        public void stop()
        {
            ChatToken.Cancel();
        }

        bool running = false;

        // STT text waiting for room in the chatbox; sttPage is what is currently shown.
        string sttQueue = "", sttPage = "", lastStt;
        int sttPageTicks;
        const int SttPageHoldTicks = 1; // each page stays ~2 ticks (3 s) before the next one

        public void UpdateChat()
        {
            while (!chat_ct.IsCancellationRequested)
            {
                string msg = "";
                string songName = null, songArtist = null;
                bool playing = false;

                var track = updateSpotify.track;
                if (track?.Item != null) // Item is null during ads/private sessions
                {
                    (string name, string artist, int durationMs) = GetPlayingItemInfo(track);

                    if (song && name != null)
                    {
                        playing = track.IsPlaying;
                        songName = name;
                        songArtist = artist;
                    }

                    if (progress && name != null && track.IsPlaying)
                    {
                        msg += GenerateProgressBar(track.ProgressMs, durationMs, 15) + "\n";
                        TimeSpan progressT = TimeSpan.FromMilliseconds(track.ProgressMs);
                        TimeSpan durationT = TimeSpan.FromMilliseconds(durationMs);
                        msg += $"{progressT.Minutes:D2}m:{progressT.Seconds:D2}s / {durationT.Minutes:D2}m:{durationT.Seconds:D2}s\n";
                    }
                }

                // Clock and STT don't depend on Spotify.
                if (time)
                    msg += DateTime.Now.ToString("T") + "\n"; // Windows long-time format, same as the UI clock

                // The song line goes first; the artist is added only if everything still fits.
                string line = "", withArtist = "";
                if (songName != null)
                {
                    line = playing ? $"-Playing: {songName}-\n" : "-Paused-\n";
                    withArtist = playing && !string.IsNullOrEmpty(songArtist) ? $"-Playing: {songName} by {songArtist}-\n" : line;
                }

                // STT gets whatever room is left. What doesn't fit stays queued and is shown
                // on the following ticks (new transcripts queue up behind it).
                string sttText = stt ? msgSst : null;
                if (!string.IsNullOrEmpty(sttText) && !ReferenceEquals(sttText, lastStt))
                {
                    lastStt = sttText;
                    sttQueue = sttQueue.Length > 0 ? sttQueue + " " + sttText.Trim() : sttText.Trim();
                }
                if (!stt)
                {
                    sttQueue = "";
                    sttPage = "";
                }
                else if (sttQueue.Length > 0 && (sttPage == "" || ++sttPageTicks > SttPageHoldTicks))
                {
                    int budget = ChatLimit - line.Length - msg.Length;
                    if (budget > 0)
                    {
                        int cut = sttQueue.Length;
                        if (cut > budget)
                        {
                            int sp = sttQueue.LastIndexOf(' ', budget);
                            cut = sp > 0 ? sp : budget;
                            if (char.IsHighSurrogate(sttQueue[cut - 1]))
                                cut--;
                        }
                        sttPage = sttQueue.Substring(0, cut).Trim();
                        sttQueue = sttQueue.Substring(cut).TrimStart();
                        sttPageTicks = 0;
                    }
                }
                msg = line + msg + sttPage;
                if (withArtist.Length > line.Length && msg.Length - line.Length + withArtist.Length <= ChatLimit)
                    msg = withArtist + msg.Substring(line.Length);

                msg = LimitChat(msg);

                try
                {
                    if (msg != "")
                    {
                        OscChatbox.SendMessage(msg, direct: true);
                        running = true;
                    }
                    else if (running)
                    {
                        // Clear the chatbox once when everything was switched off.
                        OscChatbox.SendMessage("", direct: true);
                        running = false;
                    }
                }
                catch (Exception ex)
                {
                    DebugLogger.LogWarning($"Chatbox send failed: {ex.Message}");
                }

                Thread.Sleep(1500);
            }
        }

        // VRChat's chatbox rejects/cuts anything longer than this.
        const int ChatLimit = 144;

        // Last-resort guard: never hand VRChat more than ChatLimit characters.
        internal static string LimitChat(string msg)
        {
            if (msg.Length <= ChatLimit)
                return msg;
            int cut = ChatLimit - 1;
            if (char.IsHighSurrogate(msg[cut - 1])) // don't split an emoji
                cut--;
            return msg.Substring(0, cut) + "…";
        }

        // Spotify reports the currently playing item as either a FullTrack or a
        // FullEpisode - different types, but UpdateChat only ever needs their name,
        // artist (show for episodes) and duration. Returns (null, null, 0) for anything else.
        private static (string Name, string Artist, int DurationMs) GetPlayingItemInfo(CurrentlyPlayingContext track)
        {
            switch (track.Item.Type)
            {
                case ItemType.Track:
                    FullTrack fullTrack = (FullTrack)track.Item;
                    return (fullTrack.Name, string.Join(", ", fullTrack.Artists.Select(a => a.Name)), fullTrack.DurationMs);
                case ItemType.Episode:
                    FullEpisode fullEpisode = (FullEpisode)track.Item;
                    return (fullEpisode.Name, fullEpisode.Show?.Name, fullEpisode.DurationMs);
                default:
                    return (null, null, 0);
            }
        }

        public string GenerateProgressBar(int timestamp, int duration, int progressBarLength=50)
        {
            // Calculate the percentage of song completion, clamped so a progress value
            // at or past the track end (which happens in practice near song end) can't
            // push remainingCharacters negative below.
            double percentage = duration <= 0 ? 0 : Math.Max(0, Math.Min(1, (double)timestamp / duration));

            int pastCharacters = (int)(percentage * progressBarLength);
            int remainingCharacters = progressBarLength - pastCharacters;

            return new string('█', pastCharacters) + new string('▒', remainingCharacters);
        }

        // Compiled once instead of on every call - this runs on every OSC "Strip" parameter change.
        static readonly Regex digitsRegex = new Regex(@"\d+", RegexOptions.Compiled);

        static string AddSquareBrackets(string input)
        {
            // Replace numbers in the string with numbers enclosed in square brackets
            return digitsRegex.Replace(input, match => "[" + match.Value + "]");
        }

        public float TranslateValue(float inputValue)
        {
            // Ensure the input value is within the range [-1, 1]
            inputValue = Math.Max(-1, Math.Min(1, inputValue));

            // Translate the input value to the range [-60, 12]
            return (inputValue + 1) * (12 + 60) / 2 - 60;
        }

        public float ReverseTranslateValue(float translatedValue)
        {
            // Ensure the translated value is within the range [-60, 12]
            translatedValue = Math.Max(-60, Math.Min(12, translatedValue));

            // True inverse of TranslateValue: (x+1)*(12-(-60))/2 + (-60) solved for x.
            return (translatedValue + 60) * 2 / (12 + 60) - 1;
        }

        readonly object syncLock = new object();
        readonly System.Collections.Generic.Dictionary<string, object> lastSent = new System.Collections.Generic.Dictionary<string, object>();

        // Sends only what changed since the last send, so it's cheap to call on every VoiceMeeter change.
        private void Send(string name, object value)
        {
            if (lastSent.TryGetValue(name, out var old) &&
                (value is float f ? old is float of && Math.Abs(f - of) < 0.001f : old.Equals(value)))
                return;
            lastSent[name] = value;
            OscParameter.SendAvatarParameter(name, value);
        }

        private void SyncParameter(RemoteControle remoteControle)
        {
            lock (syncLock)
            {
                // remoteControle is null when VoiceMeeter isn't installed (see MainWindow
                // ctor) - skip the strip sync but still sync the Spotify state below.
                // Uses the same layout table as the UI, so only buttons that exist are sent.
                if (remoteControle != null && MainWindow.vmEditionLayouts.TryGetValue(remoteControle.type, out var layout))
                {
                    for (int i = 0; i < layout.StripCount; i++)
                    {
                        for (int j = 1; j <= layout.AButtonCount; j++)
                            Send($"Handy/Strip{i}/A{j}", remoteControle.getBoolParameter($"Strip[{i}].A{j}"));
                        for (int j = 1; j <= layout.BButtonCount; j++)
                            Send($"Handy/Strip{i}/B{j}", remoteControle.getBoolParameter($"Strip[{i}].B{j}"));

                        Send($"Handy/Strip{i}/Mute", remoteControle.getBoolParameter($"Strip[{i}].Mute"));
                        Send($"Handy/Strip{i}/Gain", ReverseTranslateValue(remoteControle.getParameter($"Strip[{i}].Gain")));
                    }
                }

                var track = updateSpotify.track;
                if (track != null)
                    Send("Handy/Spotify/PlayPause", track.IsPlaying);
            }
        }
    }
}
