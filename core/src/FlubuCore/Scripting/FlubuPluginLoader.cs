using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace FlubuCore.Scripting
{
    /// <summary>
    /// Finds FlubuCore plugins (<see cref="FlubuPluginAttribute"/>) and lets them register their services.
    /// </summary>
    public static class FlubuPluginLoader
    {
        /// <summary>
        /// Registers services of all plugins referenced by the build script or loaded together with it
        /// (from the script's csproj, <c>[Assembly]</c>, <c>[NugetPackage]</c>, FlubuLib directory or the -ass option).
        /// </summary>
        /// <param name="services">FlubuCore's service collection.</param>
        /// <param name="script">The build script.</param>
        /// <param name="logger">Optional logger.</param>
        /// <returns>The plugins whose services were registered, in the order they were called.</returns>
        public static IReadOnlyList<IFlubuPlugin> AddFlubuPlugins(this IServiceCollection services, IBuildScript script, ILogger logger = null)
        {
            var assemblies = new List<Assembly>();
            foreach (var referencedAssembly in script.GetType().Assembly.GetReferencedAssemblies())
            {
                try
                {
                    assemblies.Add(Assembly.Load(referencedAssembly));
                }
                catch (Exception e)
                {
                    logger?.LogDebug($"Could not load script reference {referencedAssembly.FullName} while looking for flubu plugins: {e.Message}");
                }
            }

            assemblies.AddRange(AppDomain.CurrentDomain.GetAssemblies());
            return services.AddFlubuPlugins(assemblies, logger);
        }

        /// <summary>
        /// Registers services of all plugins declared with <see cref="FlubuPluginAttribute"/> in <paramref name="assemblies"/>.
        /// Each plugin type is called once, ordered by assembly name.
        /// </summary>
        /// <param name="services">FlubuCore's service collection.</param>
        /// <param name="assemblies">Assemblies to look for plugins in.</param>
        /// <param name="logger">Optional logger.</param>
        /// <returns>The plugins whose services were registered, in the order they were called.</returns>
        public static IReadOnlyList<IFlubuPlugin> AddFlubuPlugins(this IServiceCollection services, IEnumerable<Assembly> assemblies, ILogger logger = null)
        {
            var plugins = new List<IFlubuPlugin>();
            var pluginTypes = new HashSet<Type>();
            foreach (var assembly in assemblies.Where(x => x != null).Distinct().OrderBy(x => x.FullName, StringComparer.Ordinal))
            {
                IEnumerable<FlubuPluginAttribute> attributes;
                try
                {
                    attributes = assembly.GetCustomAttributes<FlubuPluginAttribute>().ToList();
                }
                catch (Exception e)
                {
                    logger?.LogDebug($"Could not read attributes of assembly {assembly.FullName} while looking for flubu plugins: {e.Message}");
                    continue;
                }

                foreach (var attribute in attributes)
                {
                    var pluginType = attribute.PluginType;
                    if (pluginType == null || !pluginTypes.Add(pluginType))
                    {
                        continue;
                    }

                    if (!typeof(IFlubuPlugin).IsAssignableFrom(pluginType) || pluginType.IsAbstract || pluginType.GetConstructor(Type.EmptyTypes) == null)
                    {
                        throw new FlubuException($"Flubu plugin '{pluginType.FullName}' declared in assembly '{assembly.GetName().Name}' must be a non abstract class that implements {nameof(IFlubuPlugin)} and has a public parameterless constructor.");
                    }

                    var plugin = (IFlubuPlugin)Activator.CreateInstance(pluginType);
                    logger?.LogDebug($"Configuring services of flubu plugin {pluginType.FullName} from {assembly.GetName().Name}.");
                    plugin.ConfigureServices(services);
                    plugins.Add(plugin);
                }
            }

            return plugins;
        }
    }
}
