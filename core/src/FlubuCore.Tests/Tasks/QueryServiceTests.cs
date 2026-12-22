using System;
using FlubuCore.Tasks.Utils;
using NSubstitute;
using Xunit;

namespace FlubuCore.Tests.Tasks
{
    public class QueryServiceTests : TaskUnitTestBase
    {
        private readonly ServiceStatusTask _task;

        public QueryServiceTests()
        {
            _task = new ServiceStatusTask("eventlog");
            Tasks.RunProgramTask("sc").Returns(RunProgramTask);
        }

        [Fact]
        public void QueryRunningService()
        {
            RunProgramTask.GetOutput().Returns(@"SERVICE_NAME: eventlog
        TYPE               : 30  WIN32
        STATE              : 4  RUNNING
                                (STOPPABLE, NOT_PAUSABLE, ACCEPTS_SHUTDOWN)
        WIN32_EXIT_CODE    : 0  (0x0)
        SERVICE_EXIT_CODE  : 0  (0x0)
        CHECKPOINT         : 0x0
        WAIT_HINT          : 0x0
        PID                : 2928
        FLAGS              :");

            _task.ExecuteVoid(Context);

            Properties.Received().Set("eventlog.status", ServiceStatus.Running, true);
        }

        [Fact]
        public void QueryStoppedService()
        {
            RunProgramTask.GetOutput().Returns(@"SERVICE_NAME: AppIDSvc
        TYPE               : 20  WIN32_SHARE_PROCESS
        STATE              : 1  STOPPED
        WIN32_EXIT_CODE    : 1077  (0x435)
        SERVICE_EXIT_CODE  : 0  (0x0)
        CHECKPOINT         : 0x0
        WAIT_HINT          : 0x0");

            _task.ExecuteVoid(Context);

            Properties.Received().Set("eventlog.status", ServiceStatus.Stopped, true);
        }

        [Fact]
        public void WaitForStopServiceTimeout()
        {
            Properties.Get<ServiceStatus>("eventlog.status", ServiceStatus.Unknown, string.Empty).Returns(ServiceStatus.Running);
            var task = new WaitForServiceStopTask("eventlog");
            Tasks.RunProgramTask("sc").Returns(RunProgramTask);
            RunProgramTask.GetOutput().Returns(@"SERVICE_NAME: AppIDSvc
        TYPE               : 20  WIN32_SHARE_PROCESS
        STATE              : 4  RUN
        WIN32_EXIT_CODE    : 1077  (0x435)
        SERVICE_EXIT_CODE  : 0  (0x0)
        CHECKPOINT         : 0x0
        WAIT_HINT          : 0x0");

            var res = task.Execute(Context);
            Assert.Equal(1, res);
        }

        [Fact]
        public void WaitForStopService()
        {
            Properties.Get<ServiceStatus>("eventlog.status", true, string.Empty).Returns(ServiceStatus.Stopped);
            var task = new WaitForServiceStopTask("eventlog");
            Tasks.RunProgramTask("sc").Returns(RunProgramTask);
            RunProgramTask.GetOutput().Returns(@"SERVICE_NAME: AppIDSvc
        TYPE               : 20  WIN32_SHARE_PROCESS
        STATE              : 1  ST
        WIN32_EXIT_CODE    : 1077  (0x435)
        SERVICE_EXIT_CODE  : 0  (0x0)
        CHECKPOINT         : 0x0
        WAIT_HINT          : 0x0");

            var res = task.Execute(Context);
            Assert.Equal(1, res);
        }
    }
}
