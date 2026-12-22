using FlubuCore.Context.FluentInterface;
using FlubuCore.Context.FluentInterface.Interfaces;
using FlubuCore.Iis.Tasks;
using FlubuCore.Scripting;
using FlubuCore.Tasks.Iis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

[assembly: FlubuPlugin(typeof(IisTasksPlugin))]

namespace FlubuCore.Iis.Tasks
{
    /// <summary>
    /// Registers the IIS task services. The flubu runner finds it through <see cref="FlubuPluginAttribute"/> when the
    /// build script references this assembly; other hosts (e.g. the flubu web api server) call <see cref="ConfigureServices"/> themselves.
    /// </summary>
    public class IisTasksPlugin : IFlubuPlugin
    {
        /// <inheritdoc />
        public void ConfigureServices(IServiceCollection services)
        {
            services.TryAddTransient<IIisTaskFluentInterface, IisTaskFluentInterface>();
            services.TryAddTransient<CreateWebsiteTask>();
            services.TryAddTransient<AddWebsiteBindingTask>();
        }
    }
}
