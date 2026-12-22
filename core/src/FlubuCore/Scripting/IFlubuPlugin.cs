using Microsoft.Extensions.DependencyInjection;

namespace FlubuCore.Scripting
{
    /// <summary>
    /// Entry point of a FlubuCore plugin (an assembly or NuGet package with additional tasks). Register it with
    /// <see cref="FlubuPluginAttribute"/> on the plugin assembly; the runner then calls <see cref="ConfigureServices"/>
    /// before the build script's own <see cref="IBuildScript.ConfigureServices"/>, so scripts can override plugin registrations.
    /// </summary>
    public interface IFlubuPlugin
    {
        /// <summary>
        /// Registers the plugin's services in FlubuCore's dependency injection container.
        /// </summary>
        /// <param name="services">FlubuCore's service collection.</param>
        void ConfigureServices(IServiceCollection services);
    }
}
