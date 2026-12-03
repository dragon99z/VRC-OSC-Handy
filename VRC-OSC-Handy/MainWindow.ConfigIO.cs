using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System.IO;
using System.Reflection;
using VRC_OSC_Handy.Config;

namespace VRC_OSC_Handy
{
    // Config file load/save (vrc_config.json, config.json) and the shutdown sequence
    // that stops every background poller before the app closes. Split out of
    // MainWindow.xaml.cs since it's a self-contained I/O concern.
    public partial class MainWindow
    {
        public void genConfig(string filename, out JObject json)
        {
            if (File.Exists(cfg_path + filename))
            {
                bool newValues = false;

                var assembly = Assembly.GetExecutingAssembly();
                string resourceName = assembly.GetName().Name.Replace("-", "_") + ".resource." + filename;

                using (Stream stream = assembly.GetManifestResourceStream(resourceName))
                using (StreamReader recourceReader = new StreamReader(stream))
                using (StreamReader file = File.OpenText(cfg_path + filename))
                using (JsonTextReader reader = new JsonTextReader(file))
                {
                    JObject internCFG = JObject.Parse(recourceReader.ReadToEnd());
                    json = (JObject)JToken.ReadFrom(reader);
                    newValues = ConfigFile.MergeDefaults(internCFG, json);
                }

                if (newValues)
                    ConfigFile.WriteAtomic(cfg_path + filename, json.ToString());
            }
            else
            {
                var assembly = Assembly.GetExecutingAssembly();
                string resourceName = assembly.GetName().Name.Replace("-", "_") + ".resource." + filename;

                using (Stream stream = assembly.GetManifestResourceStream(resourceName))
                using (StreamReader reader = new StreamReader(stream))
                {
                    string result = reader.ReadToEnd();
                    json = JObject.Parse(result);
                    ConfigFile.WriteAtomic(cfg_path + filename, json.ToString());
                }
            }
        }

        public static void stopAll()
        {
            // Each stop() is a no-op if its loop was never started.
            updateName.stop();
            updateProgess.stop();
            updateSpotify.stop();

            osc.stop();

            updateToken.Cancel();
            updateVMToken.Cancel();
            remoteControle?.LogOut(); // null when VoiceMeeter isn't installed (see MainWindow ctor)
            if (wisper != null && wisper.isRunning)
                wisper.stop();
        }

        public static void saveAll()
        {
            ConfigFile.WriteAtomic(cfg_path + "vrc_config.json", JsonConvert.SerializeObject(vrcConfig, Formatting.Indented));
            ConfigFile.WriteAtomic(cfg_path + "config.json", JsonConvert.SerializeObject(config, Formatting.Indented));
        }
    }
}
