using Newtonsoft.Json.Linq;
using System.IO;

namespace VRC_OSC_Handy.Config
{
    // Pure config-file helpers, kept free of WPF so the test project can call them.
    public static class ConfigFile
    {
        // Write to a temp file and swap it in, so a crash or power loss mid-write
        // can't leave a half-written config that blocks the next startup.
        public static void WriteAtomic(string path, string content)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, content);
            File.Move(tmp, path, true);
        }

        // Adds every section and key from the bundled defaults that the user's config
        // lacks. Never removes or overwrites user values. Returns true if anything was added.
        public static bool MergeDefaults(JObject defaults, JObject user)
        {
            bool added = false;
            foreach (var section in defaults)
            {
                if (user[section.Key] is not JObject userSection)
                {
                    // Whole section is new (or not an object): take the default one.
                    user[section.Key] = section.Value.DeepClone();
                    added = true;
                    continue;
                }

                if (section.Value is not JObject defaultSection)
                    continue;

                foreach (var key in defaultSection)
                {
                    if (!userSection.ContainsKey(key.Key))
                    {
                        userSection.Add(key.Key, key.Value.DeepClone());
                        added = true;
                    }
                }
            }
            return added;
        }
    }
}
