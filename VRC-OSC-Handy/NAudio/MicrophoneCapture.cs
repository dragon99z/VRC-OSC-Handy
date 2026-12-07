using NAudio.Wave;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using VRC_OSC_Handy.Logger;
using VRC_OSC_Handy.Osc;
using Whisper.net;
using Whisper.net.LibraryLoader;


namespace VRC_OSC_Handy.NAudio
{
    public class MicrophoneCapture
    {
        private volatile WaveInEvent waveIn;
        private WhisperFactory factory;
        private WhisperProcessor processor;

        private const int chunkDurationMs = 5000; // 5-second chunks
        private volatile bool isProcessingChunk = false;

        public void InitializeWhisper(string modelPath, string lang, bool translate)
        {
            DebugLogger.Log("Initializing whisper with " + modelPath);

            // Engine from the "Runs on" dropdown, with CPU as fallback if it can't load.
            RuntimeOptions.RuntimeLibraryOrder = Enum.TryParse(MainWindow.config.STT.Runtime, out RuntimeLibrary chosen)
                ? new List<RuntimeLibrary> { chosen, RuntimeLibrary.Cpu }.Distinct().ToList()
                : new List<RuntimeLibrary> { RuntimeLibrary.Cuda, RuntimeLibrary.Vulkan, RuntimeLibrary.Cpu };

            factory = WhisperFactory.FromPath(modelPath);
            if (translate)
                processor = factory.CreateBuilder()
                .WithLanguage(lang).WithTranslate()
                .Build();
            else
                processor = factory.CreateBuilder()
                .WithLanguage(lang)
                .Build();

            DebugLogger.Log($"Whisper initialized with {chosen.ToString()} backend.");
        }

        public void StartRecording()
        {
            waveIn = new WaveInEvent();
            waveIn.WaveFormat = new WaveFormat(16000, 16, 1); // 16kHz, 16bit, mono
            waveIn.BufferMilliseconds = chunkDurationMs;

            waveIn.DataAvailable += WaveIn_DataAvailable;
            waveIn.RecordingStopped += WaveIn_RecordingStopped;

            waveIn.StartRecording();

            DebugLogger.Log("Recording started...");
        }

        private async void WaveIn_DataAvailable(object sender, WaveInEventArgs e)
        {
            await ProcessChunkAsync(e.Buffer, e.BytesRecorded);
        }

        private async Task ProcessChunkAsync(byte[] buffer, int bytesRecorded)
        {
            if (bytesRecorded == 0)
                return;

            // WhisperProcessor isn't safe for concurrent ProcessAsync calls; if a chunk
            // is still processing when the next one arrives, drop it instead of racing.
            if (isProcessingChunk)
            {
                DebugLogger.LogWarning("Dropped audio chunk: previous chunk still processing.");
                return;
            }
            isProcessingChunk = true;

            MemoryStream wavStream = null;

            try
            {
                wavStream = ConvertRawPcmToWav(buffer, bytesRecorded, waveIn.WaveFormat);

                var resultEnumerator = processor.ProcessAsync(wavStream).GetAsyncEnumerator();

                while (await resultEnumerator.MoveNextAsync())
                {
                    var segment = resultEnumerator.Current;
                    var text = segment.Text;

                    if (string.IsNullOrWhiteSpace(text) || text == " .")
                        continue;

                    // Non-speech markers Whisper emits ([BLANK_AUDIO], [silence], [MUSIC], (music)...):
                    // debug log only, never the chatbox.
                    string trimmed = text.Trim();
                    if ((trimmed.StartsWith("[") && trimmed.EndsWith("]")) || (trimmed.StartsWith("(") && trimmed.EndsWith(")")))
                    {
                        DebugLogger.Log("[Ignored non-speech]: " + trimmed);
                        continue;
                    }

                    {
                        DebugLogger.Log("[Partial Transcript]: " + text);
                        VRCOSC.msgSst = text;
                    }
                }

                await resultEnumerator.DisposeAsync();
            }
            catch (Exception ex)
            {
                DebugLogger.LogError("Error processing chunk: " + ex.Message);
            }
            finally
            {
                if (wavStream != null)
                    wavStream.Dispose();
                isProcessingChunk = false;
            }
        }


        private void WaveIn_RecordingStopped(object sender, StoppedEventArgs e)
        {
            // The sender, not the field: a restart after a timed-out stop has already replaced it.
            var stopped = (WaveInEvent)sender;
            stopped.Dispose();
            if (waveIn == stopped)
                waveIn = null;
        }

        // Blocking; Wisper calls it on its own start/stop queue, never the UI thread.
        public void StopRecording()
        {
            if (waveIn != null)
            {
                waveIn.StopRecording();
                // RecordingStopped nulls waveIn after the last DataAvailable has fired.
                for (int i = 0; i < 40 && waveIn != null; i++)
                    Thread.Sleep(50);
            }

            // Don't free the engine under a chunk that is still being transcribed.
            while (isProcessingChunk)
                Thread.Sleep(50);

            if (processor != null)
            {
                processor.DisposeAsync().AsTask().GetAwaiter().GetResult();
                processor = null;
            }

            if (factory != null)
            {
                factory.Dispose();
                factory = null;
            }
            DebugLogger.Log("Recording stopped.");
        }

        private MemoryStream ConvertRawPcmToWav(byte[] rawPcmData, int bytesRecorded, WaveFormat format)
        {
            MemoryStream wavStream = new MemoryStream();

            using (WaveFileWriter writer = new WaveFileWriter(new IgnoreDisposeStream(wavStream), format))
            {
                writer.Write(rawPcmData, 0, bytesRecorded);
                writer.Flush();
            }

            wavStream.Position = 0;
            return wavStream;
        }

        // Moved to WhisperLanguages.cs - this is pure static language data, not
        // audio-capture logic. Kept here as pass-through properties so every existing
        // call site (MainWindow, VRCOSC, and the test project) keeps working unchanged.
        public static Dictionary<string, string> LANGUAGES => WhisperLanguages.LANGUAGES;
        public static Dictionary<string, string> TO_LANGUAGE_CODE => WhisperLanguages.TO_LANGUAGE_CODE;
    }
}
