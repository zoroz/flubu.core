using FlubuCore.Context;
using FlubuCore.Tasks.NetCore;
using NSubstitute;
using Xunit;

namespace FlubuCore.Tests.Tasks
{
    public class DotnetRestoreUnitTests : TaskUnitTestBase
    {
        private readonly DotnetRestoreTask _task;

        public DotnetRestoreUnitTests()
        {
            _task = new DotnetRestoreTask();
            _task.Executable("dotnet");
            Tasks.RunProgramTask("dotnet").Returns(RunProgramTask);
        }

        [Fact]
        public void ConfigurationAndProjectFromFluentInterfaceConfigurationTest()
        {
            _task.Project("project");
            _task.ExecuteVoid(Context);
            Assert.Single(_task.GetArguments());
            Assert.Equal("project", _task.GetArguments()[0]);
        }

        [Fact]
        public void ConfigurationAndProjectFromFluentInterfaceWithArgumentsTest()
        {
            _task.WithArguments("project");
            _task.ExecuteVoid(Context);
            Assert.Equal("project", _task.GetArguments()[0]);
        }

        [Fact]
        public void ConfigurationAndProjectFromBuildPropertiesTest()
        {
            Properties.Get<string>(BuildProps.SolutionFileName, Arg.Is<string>(x => x == null), Arg.Any<string>()).Returns("project2");
            _task.ExecuteVoid(Context);
            Assert.Single(_task.GetArguments());
            Assert.Equal("project2", _task.GetArguments()[0]);
        }

        [Fact]
        public void ProjectIsFirstArgumentTest()
        {
            _task.WithArguments("-c", "release", "somearg", "-sf");
            _task.Project("project");
            _task.ExecuteVoid(Context);
            Assert.Equal("project", _task.GetArguments()[0]);
        }
    }
}
