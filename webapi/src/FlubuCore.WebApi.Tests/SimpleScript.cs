using System.IO;
using FlubuCore.Context;
using FlubuCore.Context.FluentInterface.Interfaces;
using FlubuCore.Scripting;
using FlubuCore.Scripting.Attributes;
using NSubstitute;

namespace FlubuCore.WebApi.Tests
{
    [NugetPackage("NSubstitute", "6.2.0")]
    public class SimpleScript : DefaultBuildScript
    {
        public string RequiredParam { get; set; }

        protected override void ConfigureBuildProperties(IBuildPropertiesContext context)
        {
        }

        protected override void ConfigureTargets(ITaskContext context)
        {
            context.CreateTarget("SuccesfullTarget").Do(SuccesfullTarget, "f",
                doOptions: x => x.ForMember(m => m.Param, "FileName"));
            context.CreateTarget("FailedTarget").Do(FailedTarget);

            context.CreateTarget("FinallyTarget")
                .Group(target =>
                    {
                        target.AddTask(x => x.DeleteDirectoryTask("fakeDir", false));
                    },
                    onFinally: c =>
                    {
                        File.Create("Finally.txt");
                    });

            context.CreateTarget("RequiredTarget")
                .Requires(() => RequiredParam);

            context.CreateTarget("OnErrorTarget")
                .Group(target =>
                    {
                        target.Do(FailedTarget);
                    },
                    onFinally: c =>
                    {
                        File.Create("Finally.txt");
                    },
                    onError: (c, e) =>
                    {
                        File.Create("OnError.txt");
                    });

            context.CreateTarget("WhenTarget")
                .Do(SuccesfullTarget, "file2.txt")
                .Group(
                    target =>
                    {
                        target.Do(SuccesfullTarget, "file.txt");
                    },
                    when: c => { return false; })
                .Group(target =>
                    {
                        target.Do(SuccesfullTarget, "file3.txt");
                    },
                    when: c => { return true; });

            ITaskContext taskContext = Substitute.For<ITaskContext>();
            ITaskFluentInterface tf = Substitute.For<ITaskFluentInterface>();
            taskContext.Tasks().Returns(tf);
        }

        public void SuccesfullTarget(ITaskContext session, string fileName)
        {
            File.Create(fileName);
        }

        public void FailedTarget(ITaskContext session)
        {
            throw new TaskExecutionException("Error message", 5);
        }
    }
}
