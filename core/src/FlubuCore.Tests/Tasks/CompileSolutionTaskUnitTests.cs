using System;
using System.Collections.Generic;
using FlubuCore.Context;
using FlubuCore.Services;
using FlubuCore.Tasks.Process;
using FlubuCore.Tasks.Solution;
using NSubstitute;
using Xunit;

namespace FlubuCore.Tests.Tasks
{
    public class CompileSolutionTaskUnitTests : TaskUnitTestBase
    {
        private readonly IFlubuEnvironmentService _flubuEnviroment;
        private CompileSolutionTask _task;

        public CompileSolutionTaskUnitTests()
        {
            _flubuEnviroment = Substitute.For<IFlubuEnvironmentService>();
        }

        [Fact]
        public void IfToolsVersionIsNotSpecifiedUseHighestOne()
        {
            SetupMsBuildVersions();
            SetupRunProgramTask();

            _task = new CompileSolutionTask("x.sln", "Release", _flubuEnviroment);
            _task.ExecuteVoid(Context);
        }

        [Fact]
        public void ExactToolsVersionWasFound()
        {
            SetupMsBuildVersions();
            SetupRunProgramTask();

            _task = new CompileSolutionTask("x.sln", "Release", _flubuEnviroment);
            _task.SetToolsVersion(new Version("4.0"));
            _task.ExecuteVoid(Context);
        }

        [Fact]
        public void ToolsVersionWasNotFoundButThereIsNewerOne()
        {
            SetupMsBuildVersions(include40: false);
            SetupRunProgramTask();

            _task = new CompileSolutionTask("x.sln", "Release", _flubuEnviroment);
            _task.SetToolsVersion(new Version("4.0"));
            _task.ExecuteVoid(Context);
        }

        [Fact]
        public void ToolsVersionWasNotFoundAndThereIsNoNewerOne()
        {
            SetupMsBuildVersions(include40: false, include120: false);

            _task = new CompileSolutionTask("x.sln", "Release", _flubuEnviroment);
            _task.SetToolsVersion(new Version("4.0"));
            TaskExecutionException ex = Assert.Throws<TaskExecutionException>(() => _task.ExecuteVoid(Context));
            Assert.Equal("Requested MSBuild tools version 4.0 not found and there are no higher versions", ex.Message);
        }

        [Fact]
        public void CheckArgs()
        {
            _task = new CompileSolutionTask("x.sln", "Release", _flubuEnviroment);
            _task.WithArguments("aaa");

            Assert.Single(_task.GetArguments());
        }

        [Fact]
        public void CheckArgsWhenExecuting()
        {
            SetupMsBuildVersions(include40: false, include120: false);
            SetupRunProgramTask();

            Tasks.RunProgramTask(Arg.Any<string>()).Returns(RunProgramTask);
            _task = new CompileSolutionTask("x.sln", "Release", _flubuEnviroment);
            _task.WithArguments("aaa");
            _task.Execute(Context);
            Assert.Equal(4, _task.GetArguments().Count);
        }

        private void SetupMsBuildVersions(bool include40 = true, bool include120 = true)
        {
            IDictionary<Version, string> msbuilds = new SortedDictionary<Version, string>();
            msbuilds.Add(new Version("2.0"), "somewhere2.0");
            if (include40)
                msbuilds.Add(new Version("4.0"), "somewhere4.0");
            if (include120)
                msbuilds.Add(new Version("12.0"), "somewhere12.0");

            _flubuEnviroment.ListAvailableMSBuildToolsVersions().Returns(msbuilds);
        }

        private void SetupRunProgramTask()
        {
            Tasks.RunProgramTask(Arg.Any<string>()).Returns(RunProgramTask);
            RunProgramTask.WorkingFolder(".").Returns(RunProgramTask);
            RunProgramTask.WithArguments(Arg.Any<string>(), false).Returns(RunProgramTask);
            RunProgramTask.WithArguments(Arg.Any<string[]>()).Returns(RunProgramTask);
            RunProgramTask.WithArguments("/p:Configuration=Release", false)
                .Returns(RunProgramTask);
            RunProgramTask.WithArguments("/p:Platform=Any CPU", false).Returns(RunProgramTask);
            RunProgramTask.WithArguments("/clp:NoSummary", false).Returns(RunProgramTask);
            RunProgramTask.WithArguments("/maxcpucount:3", false).Returns(RunProgramTask);
        }
    }
}
