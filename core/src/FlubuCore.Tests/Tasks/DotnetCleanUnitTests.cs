using FlubuCore.Context;
using FlubuCore.Tasks.NetCore;
using NSubstitute;
using Xunit;

namespace FlubuCore.Tests.Tasks
{
    public class DotnetCleanUnitTests : TaskUnitTestBase
    {
        private readonly DotnetCleanTask _task;

        public DotnetCleanUnitTests()
        {
            _task = new DotnetCleanTask();
            _task.Executable("dotnet");
            Tasks.RunProgramTask("dotnet").Returns(RunProgramTask);
            Properties.Get<string>(DotNetBuildProps.BuildDir, Arg.Is<string>(x => x == null), Arg.Any<string>()).Returns("build");
            Properties.Get<string>(DotNetBuildProps.OutputDir, Arg.Is<string>(x => x == null), Arg.Any<string>()).Returns("output");
        }

        [Fact]
        public void ConfigurationAndProjectFromFluentInterfaceConfigurationTest()
        {
            _task.Project("project");
            _task.Configuration("Release");
            _task.ExecuteVoid(Context);
            Assert.Equal(3, _task.GetArguments().Count);
            Assert.Equal("project", _task.GetArguments()[0]);
            Assert.Equal("--configuration", _task.GetArguments()[1]);
            Assert.Equal("Release", _task.GetArguments()[2]);
        }

        [Fact]
        public void ConfigurationAndProjectFromFluentInterfaceWithArgumentsTest()
        {
            _task.WithArguments("project");
            _task.WithArguments("--configuration", "Release");
            _task.ExecuteVoid(Context);
            Assert.Equal("project", _task.GetArguments()[0]);
            Assert.Equal("--configuration", _task.GetArguments()[1]);
            Assert.Equal("Release", _task.GetArguments()[2]);
        }

        [Fact]
        public void ConfigurationAndProjectFromBuildPropertiesTest()
        {
            Properties.Get<string>(BuildProps.SolutionFileName, Arg.Is<string>(x => x == null), Arg.Any<string>()).Returns("project2");
            Properties.Get<string>(BuildProps.BuildConfiguration, Arg.Is<string>(x => x == null), Arg.Any<string>()).Returns("Release");
            _task.ExecuteVoid(Context);
            Assert.Equal("project2", _task.GetArguments()[0]);
            Assert.Equal("--configuration", _task.GetArguments()[1]);
            Assert.Equal("Release", _task.GetArguments()[2]);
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
