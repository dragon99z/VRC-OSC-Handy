namespace VRC_OSC_Handy.Config
{
    public class InterfaceConfig
    {
        public SpotifyConfig SpotifyConfig { get; set; }
        public STT STT { get; set; }
        public General General { get; set; } = new General();
    }

    // Settings window (gear button next to minimize).
    public class General
    {
        public bool AutoUpdate { get; set; } = true;
        public bool Particles { get; set; } = true;
    }

    public class SpotifyConfig
    {
        public bool Enabled { get; set; }
        public string ClientID { get; set; }
        public string ClientSecret { get; set; }
    }

    public class STT
    {
        public int Model { get; set; }
        public int Language { get; set; }
        public bool Translate { get; set; }
        // Whisper engine picked in the "Runs on" dropdown: "Cuda", "Vulkan" or "Cpu".
        // Empty (default) = best available.
        public string Runtime { get; set; } = "";
    }
}
