using System;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VRC_OSC_Handy.Logger;
using VRC_OSC_Handy.NAudio;
using VRC_OSC_Handy.Osc;
using Whisper.net.Ggml;
using Whisper.net.LibraryLoader;

namespace VRC_OSC_Handy.Wis
{
    public class Wisper
    {
        MicrophoneCapture whisper = new MicrophoneCapture();

        // Every start/stop runs in order on this chain, so a restart (model or
        // language change) can never free the engine the new start just created.
        readonly object gate = new object();
        Task queue = Task.CompletedTask;

        // True from start() until stop(), including while the model loads, so a
        // second click during loading stops instead of starting a second engine.
        public volatile bool isRunning = false;

        void Enqueue(Action action)
        {
            lock (gate)
                queue = queue.ContinueWith(_ => action(), TaskScheduler.Default);
        }

        public void start(string modelPath, string lang = "auto", bool translate = false)
        {
            lock (gate) // the UI click and the avatar parameter can arrive together
            {
                if (isRunning)
                    return;
                isRunning = true;
                Enqueue(() => run(modelPath, lang, translate));
            }
        }

        public void stop()
        {
            lock (gate)
            {
                if (!isRunning)
                    return;
                isRunning = false;
                VRCOSC.msgSst = null;
                Enqueue(() =>
                {
                    try
                    {
                        whisper.StopRecording();
                    }
                    catch (Exception ex)
                    {
                        DebugLogger.LogError("Stopping STT failed", ex);
                    }
                    VRCOSC.msgSst = null; // a chunk still in flight may have written it after stop()
                });
            }
            // Outside the lock: SetStatus waits for the UI thread, which may be waiting for gate.
            SetStatus("STT is not active", Color.FromArgb(255, 255, 85, 85));
        }

        private void run(string modelPath, string lang, bool translate)
        {
            if (!isRunning)
                return; // stopped again before this start got its turn

            try
            {
                if (!File.Exists(modelPath))
                {
                    string modelName = Path.GetFileNameWithoutExtension(modelPath);
                    Directory.CreateDirectory(Path.GetDirectoryName(modelPath));

                    DownloadModel(modelPath, (GgmlType)Enum.Parse(typeof(GgmlType), modelName)).GetAwaiter().GetResult();
                    DebugLogger.Log(modelName + " downloaded!");
                    Application.Current?.Dispatcher.Invoke(() =>
                        reloadModelList((Application.Current.MainWindow as MainWindow).STTModels, modelName));
                }

                whisper.InitializeWhisper(modelPath, lang, translate);
                whisper.StartRecording();
                // Whisper's real choice: a GPU engine that can't load silently falls back to CPU.
                var engine = RuntimeOptions.LoadedLibrary;
                DebugLogger.Log($"Whisper runtime: {engine}");
                if (isRunning) // not stopped during the model download/load
                    SetStatus($"STT active ({(engine == RuntimeLibrary.Cuda ? "CUDA" : engine == RuntimeLibrary.Cpu ? "CPU" : engine == RuntimeLibrary.Vulkan ? "Vulkan" : engine.ToString())})",
                    Color.FromArgb(255, 0, 255, 0));
            }
            catch (Exception ex)
            {
                DebugLogger.LogError("Starting STT failed", ex);
                isRunning = false;
                try { whisper.StopRecording(); } catch { /* best-effort cleanup of a half-started engine */ }
                SetStatus("STT failed (see log)", Color.FromArgb(255, 255, 85, 85));
            }
        }

        private static void SetStatus(string text, Color color)
        {
            Application.Current?.Dispatcher.Invoke(() =>
            {
                if (Application.Current.MainWindow is MainWindow main)
                {
                    main.STTRunning.Text = text;
                    main.STTRunning.Foreground = new SolidColorBrush(color);
                }
            });
        }

        // Drops the "(downloadable)" suffix from a model that was just downloaded.
        public void reloadModelList(ComboBox comboBox, string modelName)
        {
            foreach (ComboBoxItem item in comboBox.Items)
            {
                if (item.Content as string == modelName + " (downloadable)")
                {
                    item.Content = modelName;
                    break;
                }
            }
        }

        private static async Task DownloadModel(string fileName, GgmlType ggmlType)
        {
            DebugLogger.Log($"Downloading Model {fileName}");
            // Download to a temp file so an interrupted download isn't mistaken for a model next time.
            string tmp = fileName + ".download";
            using (var modelStream = await WhisperGgmlDownloader.Default.GetGgmlModelAsync(ggmlType))
            using (var fileWriter = File.Create(tmp))
            {
                await modelStream.CopyToAsync(fileWriter);
            }
            File.Move(tmp, fileName, true);
        }
    }
}
