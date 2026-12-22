using System;
using System.Drawing;
using FlubuCore.Infrastructure;
using Xunit;

namespace FlubuCore.Tests.Infrastructure
{
    public class ConsoleColorExtensionsTests
    {
        [Fact]
        public void WithColor_WrapsTextInTrueColorEscapeCodes_UnlessNoColorIsSet()
        {
            var colored = "text".WithColor(Color.FromArgb(255, 0, 128));

            if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("NO_COLOR")))
            {
                Assert.Equal("\u001b[38;2;255;0;128mtext\u001b[0m", colored);
            }
            else
            {
                Assert.Equal("text", colored);
            }
        }

        [Fact]
        public void WithColor_LeavesEmptyTextUnchanged()
        {
            Assert.Equal(string.Empty, string.Empty.WithColor(Color.Red));
            Assert.Null(((string)null).WithColor(Color.Red));
        }
    }
}
