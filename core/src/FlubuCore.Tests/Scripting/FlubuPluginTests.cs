using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using FlubuCore.Context;
using FlubuCore.Context.FluentInterface;
using FlubuCore.Context.FluentInterface.Interfaces;
using FlubuCore.Iis.Tasks;
using FlubuCore.Infrastructure;
using FlubuCore.Scripting;
using FlubuCore.Ssh.Tasks;
using FlubuCore.Targeting;
using FlubuCore.Tasks;
using FlubuCore.Tests.Scripting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

[assembly: FlubuPlugin(typeof(TestFlubuPlugin))]

namespace FlubuCore.Tests.Scripting
{
    public interface IGreeter
    {
        string Greet(string message);
    }

    public static class GreetTaskFluentInterfaceExtensions
    {
        public static GreetTask GreetTask(this ITaskFluentInterface flubu, string message) => flubu.Context.CreateTask<GreetTask>(message);
    }

    [Collection(nameof(FlubuTestCollection))]
    public class FlubuPluginTests : FlubuTestBase
    {
        private readonly FlubuTestFixture _fixture;

        public FlubuPluginTests(FlubuTestFixture fixture)
            : base(fixture.LoggerFactory)
        {
            _fixture = fixture;
        }

        [Fact]
        public void CreateTask_ResolvesConstructorServicesFromContainerAndRestFromArguments()
        {
            var context = CreateContext(new ServiceCollection().AddSingleton<IGreeter, TestGreeter>());

            var task = context.CreateTask<GreetTask>("hello");

            Assert.IsType<TestGreeter>(task.Greeter);
            Assert.NotNull(task.HttpClientFactory);
            Assert.Equal("hello", task.Message);
        }

        [Fact]
        public void CreateTask_TaskTypeDoesNotHaveToBeRegistered()
        {
            var context = CreateContext(new ServiceCollection().AddSingleton<IGreeter, TestGreeter>());

            var task = context.CreateTask<GreetTask>("hello");

            Assert.Equal("test greeter: hello", task.Execute(context));
        }

        [Fact]
        public void FluentInterfaces_ExposeTheirTaskContext()
        {
            Assert.Same(Context, Context.Tasks().Context);
            Assert.Same(Context, Context.CoreTasks().Context);
        }

        [Fact]
        public void PluginExtensionMethod_CreatesTaskWithServicesThroughFluentInterface()
        {
            var context = CreateContext(new ServiceCollection().AddSingleton<IGreeter, TestGreeter>());

            var result = context.Tasks().GreetTask("from extension").Execute(context);

            Assert.Equal("test greeter: from extension", result);
        }

        [Fact]
        public void AddFlubuPlugins_CallsPluginsDeclaredOnAssembly()
        {
            var services = new ServiceCollection();

            var plugins = services.AddFlubuPlugins(new[] { typeof(FlubuPluginTests).Assembly });

            Assert.IsType<TestFlubuPlugin>(Assert.Single(plugins));
            Assert.IsType<PluginGreeter>(services.BuildServiceProvider().GetRequiredService<IGreeter>());
        }

        [Fact]
        public void TaskPlugins_AreFoundThroughAssemblyAttribute()
        {
            var services = new ServiceCollection();

            var plugins = services.AddFlubuPlugins(new[] { typeof(IisTasksPlugin).Assembly, typeof(SshTasksPlugin).Assembly });

            Assert.Contains(plugins, p => p is IisTasksPlugin);
            Assert.Contains(plugins, p => p is SshTasksPlugin);
            Assert.Contains(services, s => s.ServiceType == typeof(IIisTaskFluentInterface));
        }

        [Fact]
        public void AddFlubuPlugins_CallsEachPluginOnce()
        {
            var assembly = typeof(FlubuPluginTests).Assembly;

            var plugins = new ServiceCollection().AddFlubuPlugins(new[] { assembly, assembly });

            Assert.Single(plugins);
        }

        [Fact]
        public void AddFlubuPlugins_IgnoresAssembliesWithoutPlugins()
        {
            var plugins = new ServiceCollection().AddFlubuPlugins(new[] { typeof(ITask).Assembly, typeof(object).Assembly });

            Assert.Empty(plugins);
        }

        [Fact]
        public void AddFlubuPlugins_InvalidPluginType_Throws()
        {
            var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("InvalidFlubuPlugin"), AssemblyBuilderAccess.Run);
            assembly.SetCustomAttribute(new CustomAttributeBuilder(
                typeof(FlubuPluginAttribute).GetConstructor(new[] { typeof(Type) }),
                new object[] { typeof(string) }));

            var ex = Assert.Throws<FlubuException>(() => new ServiceCollection().AddFlubuPlugins(new Assembly[] { assembly }));

            Assert.Contains("System.String", ex.Message);
        }

        [Fact]
        public void PluginRegistrations_CanBeOverriddenByScriptRegistrations()
        {
            var services = new ServiceCollection();
            services.AddFlubuPlugins(new[] { typeof(FlubuPluginTests).Assembly });

            // What a build script does in its ConfigureServices, which the runner calls after the plugins.
            services.AddSingleton<IGreeter, TestGreeter>();

            Assert.IsType<TestGreeter>(services.BuildServiceProvider().GetRequiredService<IGreeter>());
        }

        private ITaskContextInternal CreateContext(IServiceCollection services)
        {
            var provider = services
                .AddCoreComponents()
                .AddCommandComponents()
                .AddTasks()
                .BuildServiceProvider();

            var session = new BuildPropertiesSession(new TargetTree(provider, new CommandArguments()));
            session.Set(BuildProps.ProductRootDir, Directory.GetCurrentDirectory());

            return new TaskContextInternal(
                _fixture.LoggerFactory.CreateLogger<FlubuSession>(),
                session,
                new CommandArguments(),
                new TargetTree(provider, new CommandArguments()),
                new BuildServer(),
                new DotnetTaskFactory(provider),
                new FluentInterfaceFactory(provider));
        }
    }

    public class TestFlubuPlugin : IFlubuPlugin
    {
        public void ConfigureServices(IServiceCollection services)
        {
            services.AddSingleton<IGreeter, PluginGreeter>();
        }
    }

    public class PluginGreeter : IGreeter
    {
        public string Greet(string message) => $"plugin greeter: {message}";
    }

    public class TestGreeter : IGreeter
    {
        public string Greet(string message) => $"test greeter: {message}";
    }

    public class GreetTask : TaskBase<string, GreetTask>
    {
        public GreetTask(IGreeter greeter, IHttpClientFactory httpClientFactory, string message)
        {
            Greeter = greeter;
            HttpClientFactory = httpClientFactory;
            Message = message;
        }

        public IGreeter Greeter { get; }

        public IHttpClientFactory HttpClientFactory { get; }

        public string Message { get; }

        protected override string Description { get; set; } = "Greets.";

        protected override string DoExecute(ITaskContextInternal context) => Greeter.Greet(Message);
    }
}
