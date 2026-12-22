using System;
using System.Collections.Generic;
using FlubuCore.Context;
using FlubuCore.Context.FluentInterface.Interfaces;
using FlubuCore.Infrastructure;
using FlubuCore.Scripting;
using FlubuCore.Tasks.Process;
using NSubstitute;

namespace FlubuCore.Tests.Tasks
{
    public abstract class TaskUnitTestBase
    {
        protected TaskUnitTestBase()
        {
            Tasks = Substitute.For<ITaskFluentInterface>();
            CoreTasks = Substitute.For<ICoreTaskFluentInterface>();
            Context = Substitute.For<ITaskContextInternal>();
            CommandArguments = Substitute.For<CommandArguments>();
            Properties = Substitute.For<IBuildPropertiesSession>();
            Context.Properties.Returns(Properties);
            Context.Tasks().Returns(Tasks);
            Context.CoreTasks().Returns(CoreTasks);
            Context.Args.Returns(CommandArguments);
            Context.ScriptArgs.Returns(new DictionaryWithDefault<string, string>());

            RunProgramTask = Substitute.For<IRunProgramTask>();
            RunProgramTask.WithArguments(Arg.Any<string>(), false).Returns(RunProgramTask);
            RunProgramTask.WithArguments(Arg.Any<string[]>()).Returns(RunProgramTask);
            RunProgramTask.WorkingFolder(Arg.Any<string>()).Returns(RunProgramTask);
            RunProgramTask.CaptureErrorOutput().Returns(RunProgramTask);
            RunProgramTask.CaptureOutput().Returns(RunProgramTask);
            RunProgramTask.DoNotLogTaskExecutionInfo().Returns(RunProgramTask);
            RunProgramTask.AddPrefixToAdditionalOptionKey(Arg.Any<Func<string, string>>()).Returns(RunProgramTask);
            RunProgramTask.AddNewAdditionalOptionPrefix(Arg.Any<string>())
                .Returns(RunProgramTask);
            RunProgramTask.AddNewAdditionalOptionPrefix(Arg.Any<List<string>>())
                .Returns(RunProgramTask);
            RunProgramTask.ChangeAdditionalOptionKeyValueSeperator(Arg.Any<char>())
                .Returns(RunProgramTask);
            RunProgramTask.ChangeDefaultAdditionalOptionPrefix(Arg.Any<string>())
                .Returns(RunProgramTask);
        }

        protected ITaskContextInternal Context { get; set; }

        protected CommandArguments CommandArguments { get; set; }

        protected IBuildPropertiesSession Properties { get; set; }

        protected ITaskFluentInterface Tasks { get; set; }

        protected ICoreTaskFluentInterface CoreTasks { get; set; }

        protected IRunProgramTask RunProgramTask { get; set; }
    }
}
