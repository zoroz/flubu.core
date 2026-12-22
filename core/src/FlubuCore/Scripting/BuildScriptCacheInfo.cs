using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace FlubuCore.Scripting
{
    /// <summary>
    /// Stored next to a compiled build script (BuildScript.cache beside BuildScript.dll, one entry per line): what a run with the cached
    /// assembly needs (the script's runtime assemblies), so it skips resolving compile references and NuGet packages,
    /// and what the cached assembly depends on beyond the script's source files, so a changed runner or restore
    /// recompiles the script.
    /// </summary>
    internal class BuildScriptCacheInfo
    {
        private const int CurrentFormat = 1;

        public int Format { get; set; }

        /// <summary>
        /// Module version id of the FlubuCore assembly the script was compiled against; differs for every FlubuCore build.
        /// </summary>
        public Guid FlubuCore { get; set; }

        /// <summary>
        /// Files (e.g. NuGet restore results) and their last write time (UTC ticks, 0 when the file did not exist).
        /// </summary>
        public Dictionary<string, long> Inputs { get; set; } = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Assemblies to load before the cached script assembly (NuGet packages, csproj and script references).
        /// </summary>
        public List<string> RuntimeAssemblies { get; set; } = new List<string>();

        public static string GetCacheFilePath(string buildScriptAssemblyPath)
        {
            return Path.ChangeExtension(buildScriptAssemblyPath, "cache");
        }

        public static BuildScriptCacheInfo Create(IEnumerable<string> inputFiles, IEnumerable<string> runtimeAssemblies)
        {
            var info = new BuildScriptCacheInfo
            {
                Format = CurrentFormat,
                FlubuCore = GetFlubuCoreId(),
                RuntimeAssemblies = runtimeAssemblies.ToList(),
            };

            foreach (var inputFile in inputFiles.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                info.Inputs[Path.GetFullPath(inputFile)] = GetLastWriteTicks(inputFile);
            }

            return info;
        }

        /// <summary>
        /// Reads the cache info stored for <paramref name="buildScriptAssemblyPath"/>; null when there is none or it can't be read.
        /// </summary>
        public static BuildScriptCacheInfo Read(string buildScriptAssemblyPath)
        {
            var cacheFilePath = GetCacheFilePath(buildScriptAssemblyPath);
            if (!File.Exists(cacheFilePath))
            {
                return null;
            }

            // A plain line format, not JSON: reading it is on the path of every run with a cached script, and
            // loading a JSON serializer costs more than everything this cache saves.
            try
            {
                var info = new BuildScriptCacheInfo();
                foreach (var line in File.ReadAllLines(cacheFilePath))
                {
                    var separator = line.IndexOf(' ');
                    if (separator < 0)
                    {
                        continue;
                    }

                    var key = line.Substring(0, separator);
                    var value = line.Substring(separator + 1);
                    switch (key)
                    {
                        case "format":
                            info.Format = int.Parse(value, CultureInfo.InvariantCulture);
                            break;
                        case "flubucore":
                            info.FlubuCore = Guid.Parse(value);
                            break;
                        case "input":
                            var pathStart = value.IndexOf(' ');
                            info.Inputs[value.Substring(pathStart + 1)] = long.Parse(value.Substring(0, pathStart), CultureInfo.InvariantCulture);
                            break;
                        case "assembly":
                            info.RuntimeAssemblies.Add(value);
                            break;
                    }
                }

                return info;
            }
            catch (Exception)
            {
                return null;
            }
        }

        public void Write(string buildScriptAssemblyPath)
        {
            var lines = new List<string>
            {
                "format " + Format.ToString(CultureInfo.InvariantCulture),
                "flubucore " + FlubuCore.ToString("D"),
            };

            lines.AddRange(Inputs.Select(x => $"input {x.Value.ToString(CultureInfo.InvariantCulture)} {x.Key}"));
            lines.AddRange(RuntimeAssemblies.Select(x => "assembly " + x));
            File.WriteAllLines(GetCacheFilePath(buildScriptAssemblyPath), lines);
        }

        /// <summary>
        /// Returns why the cached assembly can't be used, or null when it can.
        /// </summary>
        public string GetInvalidReason()
        {
            if (Format != CurrentFormat)
            {
                return $"cache format {Format}";
            }

            if (FlubuCore != GetFlubuCoreId())
            {
                return "compiled with another FlubuCore build";
            }

            foreach (var input in Inputs ?? new Dictionary<string, long>())
            {
                if (GetLastWriteTicks(input.Key) != input.Value)
                {
                    return $"'{input.Key}' changed";
                }
            }

            foreach (var assembly in RuntimeAssemblies ?? new List<string>())
            {
                if (!File.Exists(assembly))
                {
                    return $"'{assembly}' not found";
                }
            }

            return null;
        }

        private static Guid GetFlubuCoreId()
        {
            return typeof(BuildScriptCacheInfo).Assembly.ManifestModule.ModuleVersionId;
        }

        private static long GetLastWriteTicks(string file)
        {
            return File.Exists(file) ? File.GetLastWriteTimeUtc(file).Ticks : 0;
        }
    }
}
