using System;
using VRC_OSC_Handy.Func;
using Xunit;

namespace VRC_OSC_Handy.Tests
{
    public class AppUpdaterTests
    {
        [Theory]
        [InlineData("v1.0.8", "1.0.7.0", true)]
        [InlineData("v1.1.0", "1.0.9.0", true)]
        [InlineData("v1.0.7", "1.0.7.0", false)] // same release: exe has a 4th part, tag doesn't
        [InlineData("v1.0.6", "1.0.7.0", false)]
        [InlineData("not-a-version", "1.0.7.0", false)]
        [InlineData(null, "1.0.7.0", false)]
        public void IsNewer(string tag, string current, bool expected)
        {
            Assert.Equal(expected, AppUpdater.IsNewer(tag, Version.Parse(current)));
        }
    }
}
