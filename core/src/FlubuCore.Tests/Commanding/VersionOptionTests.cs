using System;
using System.IO;
using System.Threading.Tasks;
using Xunit;

namespace FlubuCore.Tests.Commanding
{
    public class VersionOptionTests
    {
        [Theory]
        [InlineData("--version")]
        [InlineData("build", "--version")]
        public async Task VersionOption_PrintsVersion_WithoutRunningAScript(params string[] args)
        {
            var originalOut = Console.Out;
            var output = new StringWriter();
            Console.SetOut(output);
            int result;
            try
            {
                result = await FlubuEntryPoint.MainAsync(args);
            }
            finally
            {
                Console.SetOut(originalOut);
            }

            Assert.Equal(0, result);

            // Console.Out is process-wide: tests running in parallel may write to it too, so look for the line.
            Assert.Contains(FlubuEntryPoint.GetVersion(), output.ToString().Split(new[] { Environment.NewLine }, StringSplitOptions.None));
            Assert.Matches(@"^\d+\.\d+\.\d+", FlubuEntryPoint.GetVersion());
            Assert.DoesNotContain("+", FlubuEntryPoint.GetVersion());
        }
    }
}
