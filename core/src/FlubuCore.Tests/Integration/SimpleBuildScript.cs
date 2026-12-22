using FlubuCore.Context;
using FlubuCore.Context.FluentInterface.Interfaces;
using FlubuCore.Scripting;
using Xunit;

namespace FlubuCore.Tests.Integration
{
    public class SimpleBuildScript : DefaultBuildScript
    {
        protected override void ConfigureBuildProperties(IBuildPropertiesContext context)
        {
        }

        protected override void ConfigureTargets(ITaskContext context)
        {
            var test = context.CreateTarget("test")
                .AddTask(s => s.CopyFileTask("t1", "t2", false));

            var test1 = context.CreateTarget("test1")
                .DependsOn(test);

            var restore = context
                .CreateTarget("restore")
                .AddCoreTask(s => s.Restore());

            var init = context
                .CreateTarget("init")
                .AddTask(s => s.FetchBuildVersionFromFileTask())
                .AddTask(s => s.FetchVersionFromExternalSourceTask())
                .AddCoreTask(s => s.UpdateNetCoreVersionTask("a"));

            var package = context
                .CreateTarget("package")
                .DependsOn(init, restore);

            context.CreateTarget("Linux")
                .AddCoreTask(x => x.LinuxTasks().SystemCtlTask("a", "b"))
                .AddCoreTask(x => x.LinuxTasks().SystemCtlTask("a", "b"));

            context.CreateTarget("IIS")
                .AddTask(x => x.IisTasks().CreateWebsiteTask())
                .AddTask(x => x.IisTasks().DeleteAppPoolTask("test"));

            context.CreateTarget("Do").Do(DoExample, "test");
        }

        private void DoExample(ITaskContext context, string parameter)
        {
            Assert.Equal("test", parameter);
        }
    }
}