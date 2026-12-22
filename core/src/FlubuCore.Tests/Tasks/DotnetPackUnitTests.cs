using FlubuCore.Context;
using FlubuCore.Tasks.NetCore;
using NSubstitute;
using Xunit;

namespace FlubuCore.Tests.Tasks
{
    public class DotnetPackUnitTests : TaskUnitTestBase
    {
        private readonly DotnetPackTask _task;

        public DotnetPackUnitTests()
        {
            _task = new DotnetPackTask();
            _task.Executable("dotnet");
            Tasks.RunProgramTask("dotnet").Returns(RunProgramTask);
        }

        [Fact]
        public void ConfigurationFromFluentInterfaceConfigurationTest()
        {
            _task.Configuration("Release");
            _task.ExecuteVoid(Context);
            Assert.Equal(2, _task.GetArguments().Count);
            Assert.Equal("--configuration", _task.GetArguments()[0]);
            Assert.Equal("Release", _task.GetArguments()[1]);
        }

        [Fact]
        public void ConfigurationFromFluentInterfaceWithArgumentsTest()
        {
            _task.WithArguments("--configuration", "Release");
            _task.ExecuteVoid(Context);
            Assert.Equal("--configuration", _task.GetArguments()[0]);
            Assert.Equal("Release", _task.GetArguments()[1]);
        }

        [Fact]
        public void ConfigurationFromBuildPropertiesTest()
        {
            Properties.Get<string>(BuildProps.BuildConfiguration, Arg.Is<string>(x => x == null), Arg.Any<string>()).Returns("Release");
            _task.ExecuteVoid(Context);
            Assert.Equal("--configuration", _task.GetArguments()[0]);
            Assert.Equal("Release", _task.GetArguments()[1]);
        }
    }
}
