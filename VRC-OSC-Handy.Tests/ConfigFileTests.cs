using Newtonsoft.Json.Linq;
using VRC_OSC_Handy.Config;
using Xunit;

namespace VRC_OSC_Handy.Tests
{
    // Covers the startup config migration: new defaults are added, user values are never touched.
    public class ConfigFileTests
    {
        [Fact]
        public void MergeDefaults_AddsMissingKeyAndKeepsUserValues()
        {
            var defaults = JObject.Parse("{ 'STT': { 'Model': 0, 'Translate': false } }");
            var user = JObject.Parse("{ 'STT': { 'Model': 3 } }");

            Assert.True(ConfigFile.MergeDefaults(defaults, user));
            Assert.Equal(3, (int)user["STT"]["Model"]);
            Assert.False((bool)user["STT"]["Translate"]);
        }

        [Fact]
        public void MergeDefaults_AddsWholeMissingSection()
        {
            // Regression: a brand-new top-level section used to throw NullReferenceException at startup.
            var defaults = JObject.Parse("{ 'SpotifyConfig': { 'Enabled': false }, 'STT': { 'Model': 0 } }");
            var user = JObject.Parse("{ 'SpotifyConfig': { 'Enabled': true } }");

            Assert.True(ConfigFile.MergeDefaults(defaults, user));
            Assert.Equal(0, (int)user["STT"]["Model"]);
            Assert.True((bool)user["SpotifyConfig"]["Enabled"]);
        }

        [Fact]
        public void MergeDefaults_NothingMissing_ReturnsFalse()
        {
            var defaults = JObject.Parse("{ 'STT': { 'Model': 0 } }");
            var user = JObject.Parse("{ 'STT': { 'Model': 2, 'Extra': 1 } }");

            Assert.False(ConfigFile.MergeDefaults(defaults, user));
            Assert.Equal(1, (int)user["STT"]["Extra"]);
        }
    }
}
