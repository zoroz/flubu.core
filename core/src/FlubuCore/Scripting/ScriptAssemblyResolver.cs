using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace FlubuCore.Scripting
{
    /// <summary>
    /// Loads a build script's assemblies (NuGet packages, csproj and script references) on .NET Framework, which has no
    /// AssemblyLoadContext: an AppDomain.AssemblyResolve handler loads them by name when the script first needs them.
    /// </summary>
    internal static class ScriptAssemblyResolver
    {
        private static readonly Dictionary<string, string> AssemblyPaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        private static bool _registered;

        /// <summary>
        /// Makes the assemblies at <paramref name="assemblyPaths"/> resolvable by name; the first path registered for a name wins.
        /// </summary>
        public static void Register(IEnumerable<string> assemblyPaths)
        {
            lock (AssemblyPaths)
            {
                foreach (var assemblyPath in assemblyPaths)
                {
                    var name = Path.GetFileNameWithoutExtension(assemblyPath);
                    if (!AssemblyPaths.ContainsKey(name))
                    {
                        AssemblyPaths.Add(name, assemblyPath);
                    }
                }

                if (!_registered)
                {
                    AppDomain.CurrentDomain.AssemblyResolve += Resolve;
                    _registered = true;
                }
            }
        }

        internal static Assembly Resolve(object sender, ResolveEventArgs args)
        {
            var name = new AssemblyName(args.Name).Name;
            string path;
            lock (AssemblyPaths)
            {
                if (!AssemblyPaths.TryGetValue(name, out path))
                {
                    return null;
                }
            }

            var loaded = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(x =>
                !x.IsDynamic && string.Equals(x.GetName().Name, name, StringComparison.OrdinalIgnoreCase));
            return loaded ?? Assembly.LoadFrom(path);
        }
    }
}
