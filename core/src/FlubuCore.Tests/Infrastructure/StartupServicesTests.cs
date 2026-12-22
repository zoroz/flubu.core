using System.Linq;
using FlubuCore.Scripting.Analysis.Processors;
using Xunit;

namespace FlubuCore.Tests.Infrastructure
{
    public class StartupServicesTests
    {
        [Fact]
        public void StartupServices_RegisterEachScriptProcessorOnce()
        {
            // ScriptAnalyzer runs every registered IScriptProcessor on each script line: a duplicate registration runs
            // a processor twice and, for attributes such as [Include] or [NugetPackage], adds their entries twice.
            var processors = FlubuEntryPoint.CreateStartupServices()
                .Where(x => x.ServiceType == typeof(IScriptProcessor))
                .Select(x => x.ImplementationType)
                .ToList();

            Assert.NotEmpty(processors);
            Assert.Equal(processors.Count, processors.Distinct().Count());
        }
    }
}
