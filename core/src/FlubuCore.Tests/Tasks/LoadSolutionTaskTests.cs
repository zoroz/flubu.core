using FlubuCore.Tasks.Solution;
using FlubuCore.Tasks.Solution.VSSolutionBrowsing;
using NSubstitute;
using Xunit;

namespace FlubuCore.Tests.Tasks
{
    public class LoadSolutionTaskTests : TaskUnitTestBase
    {
        [Fact]
        public void LoadSimpleSolutionWithDuplicateProps()
        {
            var task = new LoadSolutionTask("TestData/TestSln.sln");
            task.ExecuteVoid(Context);
            Properties.Received().Set<VSSolution>("solution", Arg.Any<VSSolution>(), true);
        }
    }
}
