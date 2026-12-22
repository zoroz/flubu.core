using FlubuCore.Context;
using FlubuCore.Context.FluentInterface;
using FlubuCore.Context.FluentInterface.Interfaces;
using FlubuCore.Infrastructure;
using FlubuCore.Targeting;
using NSubstitute;
using Xunit;

namespace FlubuCore.Tests.Context
{
    public class TargetFluentInterfaceTests
    {
        private readonly TargetFluentInterface _fluent;
        private readonly ITaskContextInternal _context;
        private readonly ITargetInternal _target;

        public TargetFluentInterfaceTests()
        {
            _context = Substitute.For<ITaskContextInternal>();
            _target = Substitute.For<ITargetInternal>();

            _fluent = new TargetFluentInterface();

            _fluent.Target = _target;
            _fluent.Context = _context;
            _fluent.CoreTaskFluent = new CoreTaskFluentInterface(new LinuxTaskFluentInterface(), new ToolsFluentInterface());
            _fluent.TaskFluent = new TaskFluentInterface(new GitFluentInterface(), new DockerFluentInterface(), new HttpClientFactory());
        }

        [Fact]
        public void DependsOnStringTest()
        {
            ITarget t = _fluent.DependsOn("target1");
            Assert.NotNull(t);

            _target.Received(1).DependsOn("target1");
        }

        [Fact]
        public void DependsOnTargetTest()
        {
            ITargetInternal target1 = Substitute.For<ITargetInternal>();
            ITarget t = _fluent.DependsOn(target1);
            Assert.NotNull(t);
            _target.Received(1).DependsOn(target1);
        }
    }
}
