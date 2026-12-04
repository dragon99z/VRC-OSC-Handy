using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using VRC_OSC_Handy.NAudio;
using Whisper.net.Ggml;

namespace VRC_OSC_Handy
{
    // The speech-to-text (Whisper) settings UI - model picker, language picker,
    // translate checkbox, enable button - plus the clock display. Split out of
    // MainWindow.xaml.cs since it's a self-contained settings area.
    public partial class MainWindow
    {
        private void Time_Loaded(object sender, RoutedEventArgs e)
        {
            ct = updateToken.Token;
            Task.Run(() =>
            {
                while (!ct.IsCancellationRequested)
                {
                    try
                    {
                        // "T" = the user's Windows long-time format (12/24-hour, separators, AM/PM text).
                        string now = DateTime.Now.ToString("T");
                        Time.Dispatcher.Invoke(() => Time.Text = now);
                    }
                    catch (Exception) { /* dispatcher shutting down; the loop ends with the app */ }
                    Thread.Sleep(250);
                }
            }, updateToken.Token);
        }

        private void STTModels_Loaded(object sender, RoutedEventArgs e)
        {
            ComboBox comboBox = sender as ComboBox;

            foreach (string ggmlType in Enum.GetNames(typeof(GgmlType)))
            {
                bool downloaded = File.Exists(Path.Combine(modelsDir, ggmlType + ".bin"));
                comboBox.Items.Add(new ComboBoxItem
                {
                    Content = downloaded ? ggmlType : ggmlType + " (downloadable)",
                    Tag = ggmlType,
                });
            }
            comboBox.SelectedIndex = config.STT.Model;
            modelPath = ModelPathFor(comboBox.SelectedItem);
        }

        // Tag holds the bare GgmlType name; Content may carry " (downloadable)".
        private static string ModelPathFor(object comboBoxItem) =>
            Path.Combine(modelsDir, (string)((ComboBoxItem)comboBoxItem).Tag + ".bin");

        private void STTModels_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ComboBox comboBox = sender as ComboBox;
            if (comboBox.IsLoaded)
            {
                bool wasRunning = false;
                if (wisper.isRunning)
                {
                    wasRunning = true;
                    wisper.stop();
                }

                config.STT.Model = comboBox.SelectedIndex;
                modelPath = ModelPathFor(comboBox.SelectedItem);
                if (wasRunning)
                    wisper.start(modelPath, MicrophoneCapture.LANGUAGES.Keys.ElementAt(config.STT.Language), config.STT.Translate);
            }

        }

        private void STTEnablex_Click(object sender, RoutedEventArgs e)
        {
            if (wisper.isRunning)
            {
                wisper.stop(); // sets the "not active" label itself
            }
            else
            {
                wisper.start(modelPath, MicrophoneCapture.LANGUAGES.Keys.ElementAt(config.STT.Language), config.STT.Translate);
                STTRunning.Text = "STT starting...";
                STTRunning.Foreground = new SolidColorBrush(Color.FromArgb(255, 255, 255, 0));
            }
        }

        // Whisper.net 1.9.1's CUDA engine links against CUDA 13 (cudart64_13.dll);
        // update both together if the Whisper.net version changes.
        private const string CudaRuntimeDll = "cudart64_13.dll";
        private const string CudaDownloadUrl = "https://developer.nvidia.com/cuda-downloads";

        // "Runs on" dropdown: only the engines this PC can use, best first. Tag is the
        // RuntimeLibrary name, stored in config.STT.Runtime. The CUDA download button
        // shows for NVIDIA drivers without the CUDA Toolkit.
        private void STTRuntime_Loaded(object sender, RoutedEventArgs e)
        {
            bool nvidiaDriver = CanLoadLibrary("nvcuda.dll");
            string cudaVersion = nvidiaDriver ? GetCudaVersion() : null;

            if (cudaVersion != null)
                STTRuntime.Items.Add(new ComboBoxItem { Content = $"GPU (CUDA {cudaVersion})", Tag = "Cuda" });
            // Vulkan ships with AMD, Intel and NVIDIA drivers, so it also covers cards CUDA 13 doesn't.
            if (CanLoadLibrary("vulkan-1.dll"))
                STTRuntime.Items.Add(new ComboBoxItem { Content = "GPU (Vulkan)", Tag = "Vulkan" });
            STTRuntime.Items.Add(new ComboBoxItem { Content = "CPU", Tag = "Cpu" });

            STTCudaDownload.Visibility = nvidiaDriver && cudaVersion == null ? Visibility.Visible : Visibility.Collapsed;

            // Saved choice if this PC still offers it, otherwise the best one.
            STTRuntime.SelectedItem = STTRuntime.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == config.STT.Runtime)
                                      ?? STTRuntime.Items[0];
        }

        private void STTRuntime_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (STTRuntime.SelectedItem is not ComboBoxItem item)
                return;
            config.STT.Runtime = (string)item.Tag;

            // Whisper loads its native engine once per process; switching after that needs a restart.
            var loaded = Whisper.net.LibraryLoader.RuntimeOptions.LoadedLibrary;
            if (loaded != null && loaded.ToString() != config.STT.Runtime)
            {
                STTRunning.Text = "Restart app to switch";
                STTRunning.Foreground = new SolidColorBrush(Color.FromArgb(255, 255, 255, 0));
            }
        }

        [System.Runtime.InteropServices.DllImport(CudaRuntimeDll)]
        private static extern int cudaRuntimeGetVersion(out int version);

        // Version of the CUDA runtime that will actually load (e.g. 13050 -> "13.5"), or null without one.
        private static string GetCudaVersion()
        {
            try
            {
                return cudaRuntimeGetVersion(out int v) == 0 ? $"{v / 1000}.{v % 1000 / 10}" : null;
            }
            catch (Exception)
            {
                return null; // DLL missing or unusable: no CUDA
            }
        }

        // CUDA 13 installs its DLLs to %CUDA_PATH%\bin\x64 and doesn't put that on PATH,
        // so neither our check nor Whisper could find them. Called once at startup.
        internal static void AddCudaToPath()
        {
            // Machine value first: a shell started before the CUDA install still has an old one.
            string cuda = Environment.GetEnvironmentVariable("CUDA_PATH", EnvironmentVariableTarget.Machine)
                          ?? Environment.GetEnvironmentVariable("CUDA_PATH");
            if (string.IsNullOrEmpty(cuda))
                return;

            string bin = Path.Combine(cuda, "bin", "x64");
            if (Directory.Exists(bin))
                Environment.SetEnvironmentVariable("PATH", bin + ";" + Environment.GetEnvironmentVariable("PATH"));
        }

        // Same DLL search Whisper uses (app folder, System32, PATH), so the answer matches what it will load.
        private static bool CanLoadLibrary(string dll)
        {
            if (!System.Runtime.InteropServices.NativeLibrary.TryLoad(dll, out IntPtr handle))
                return false;
            System.Runtime.InteropServices.NativeLibrary.Free(handle);
            return true;
        }

        private void STTCudaDownload_Click(object sender, RoutedEventArgs e)
        {
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(CudaDownloadUrl) { UseShellExecute = true });
        }

        private void STTLanguage_Loaded(object sender, RoutedEventArgs e)
        {
            ComboBox comboBox = sender as ComboBox;

            foreach (KeyValuePair<string, string> language in MicrophoneCapture.LANGUAGES)
            {
                ComboBoxItem item = new ComboBoxItem();
                item.Content = language.Value;
                item.Tag = language.Key;
                comboBox.Items.Add(item);
            }
            comboBox.SelectedIndex = config.STT.Language;
        }

        private void STTLanguage_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ComboBox comboBox = sender as ComboBox;
            if (comboBox.IsLoaded)
            {
                config.STT.Language = comboBox.SelectedIndex;
                bool wasRunning = false;
                if (wisper.isRunning)
                {
                    wasRunning = true;
                    wisper.stop();
                }

                if (wasRunning)
                {
                    wisper.start(modelPath, MicrophoneCapture.LANGUAGES.Keys.ElementAt(config.STT.Language), config.STT.Translate);
                }

            }
        }

        private void STTTranslate_Loaded(object sender, RoutedEventArgs e)
        {
            CheckBox checkBox = sender as CheckBox;
            checkBox.IsChecked = config.STT.Translate;
        }

        private void STTTranslate_Unchecked(object sender, RoutedEventArgs e)
        {
            config.STT.Translate = false;
        }

        private void STTTranslate_Checked(object sender, RoutedEventArgs e)
        {
            config.STT.Translate = true;
        }
    }
}
