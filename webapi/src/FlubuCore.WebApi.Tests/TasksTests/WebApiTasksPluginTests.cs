using System.IO;
using FlubuCore.Context;
using FlubuCore.Context.FluentInterface;
using FlubuCore.Context.FluentInterface.Interfaces;
using FlubuCore.Infrastructure;
using FlubuCore.Scripting;
using FlubuCore.Targeting;
using FlubuCore.Tasks;
using FlubuCore.Tasks.FlubuWebApi;
using FlubuCore.WebApi.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace FlubuCore.WebApi.Tests.TasksTests
{
    public class WebApiTasksPluginTests
    {
        private readonly ITaskContextInternal _context;

        public WebApiTasksPluginTests()
        {
            var services = new ServiceCollection()
                .AddCoreComponents()
                .AddCommandComponents()
                .AddTasks();

            services.AddFlubuPlugins(new[] { typeof(WebApiTasksPlugin).Assembly });

            var provider = services.BuildServiceProvider();
            var session = new BuildPropertiesSession(new TargetTree(provider, new CommandArguments()));
            session.Set(BuildProps.ProductRootDir, Directory.GetCurrentDirectory());

            _context = new TaskContextInternal(
                NullLogger<FlubuSession>.Instance,
                session,
                new CommandArguments(),
                new TargetTree(provider, new CommandArguments()),
                new BuildServer(),
                new DotnetTaskFactory(provider),
                new FluentInterfaceFactory(provider));
        }

        [Fact]
        public void Plugin_IsFoundThroughAssemblyAttributeAndRegistersServices()
        {
            var services = new ServiceCollection();

            var plugins = services.AddFlubuPlugins(new[] { typeof(WebApiTasksPlugin).Assembly });

            Assert.Contains(plugins, p => p is WebApiTasksPlugin);
            Assert.Contains(services, s => s.ServiceType == typeof(IWebApiClientFactory));
            Assert.Contains(services, s => s.ServiceType == typeof(IWebApiFluentInterface));
        }

        [Fact]
        public void ResolveUploadPackageTask()
        {
            Assert.NotNull(_context.Tasks().FlubuWebApiTasks().UploadPackageTask("test", "test"));
        }

        [Fact]
        public void ResolveExecuteScriptTask()
        {
            Assert.NotNull(_context.Tasks().FlubuWebApiTasks().ExecuteScriptTask("command", "test"));
        }

        [Fact]
        public void ResolveGetTokenTask()
        {
            Assert.NotNull(_context.Tasks().FlubuWebApiTasks().GetTokenTask("user", "pass"));
        }

        [Fact]
        public void ResolveDeletePackagesTask()
        {
            Assert.NotNull(_context.Tasks().FlubuWebApiTasks().DeletePackagesTask());
        }

        [Fact]
        public void ResolveUploadScriptTask()
        {
            Assert.NotNull(_context.Tasks().FlubuWebApiTasks().UploadScriptTask("test"));
        }

        [Fact]
        public void ResolveDownloadReportTasks()
        {
            Assert.NotNull(_context.Tasks().FlubuWebApiTasks().DownloadReportsTask("test.zip"));
        }

        [Fact]
        public void ResolveDeleteReportTasks()
        {
            Assert.NotNull(_context.Tasks().FlubuWebApiTasks().DeleteReportsTask());
        }
    }
}
