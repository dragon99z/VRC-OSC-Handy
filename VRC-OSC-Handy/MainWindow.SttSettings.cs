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
                    // "T" = the user's Windows long-time format (12/24-hour, separators, AM/PM text).
                    string now = DateTime.Now.ToString("T");
                    Time.Dispatcher.Invoke(() => Time.Text = now);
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
