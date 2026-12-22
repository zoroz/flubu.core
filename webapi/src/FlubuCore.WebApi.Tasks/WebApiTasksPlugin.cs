using FlubuCore.Context.FluentInterface;
using FlubuCore.Context.FluentInterface.Interfaces;
using FlubuCore.Scripting;
using FlubuCore.Tasks.FlubuWebApi;
using FlubuCore.WebApi.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

[assembly: FlubuPlugin(typeof(WebApiTasksPlugin))]

namespace FlubuCore.WebApi.Tasks
{
    /// <summary>
    /// Registers the services FlubuCore web api tasks need. The flubu runner finds it through
    /// <see cref="FlubuPluginAttribute"/> when the build script references this assembly; other hosts
    /// (e.g. the flubu web api server) call <see cref="ConfigureServices"/> themselves.
    /// </summary>
    public class WebApiTasksPlugin : IFlubuPlugin
    {
        /// <inheritdoc />
        public void ConfigureServices(IServiceCollection services)
        {
            services.TryAddSingleton<IWebApiClientFactory, WebApiClientFactory>();
            services.TryAddTransient<IWebApiFluentInterface, WebApiFluentInterface>();
            services.TryAddTransient<DeletePackagesTask>();
            services.TryAddTransient<DeleteReportsTask>();
        }
    }
}
