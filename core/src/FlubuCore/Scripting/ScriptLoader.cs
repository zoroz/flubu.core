using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Loader;
using System.Text;
using System.Threading.Tasks;
using FlubuCore.Infrastructure;
using FlubuCore.IO.Wrappers;
using FlubuCore.Scripting.Analysis;
using FlubuCore.Scripting.Attributes.Config;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Scripting;
using Microsoft.CodeAnalysis.Emit;
using Microsoft.CodeAnalysis.Scripting;
using Microsoft.CodeAnalysis.Text;
using Microsoft.Extensions.DependencyModel;
using Microsoft.Extensions.DependencyModel.Resolution;
using Microsoft.Extensions.Logging;
using TypeInfo = System.Reflection.TypeInfo;

namespace FlubuCore.Scripting
{
    using System.Security.Cryptography;

    public class ScriptLoader : IScriptLoader
    {
        public static readonly string[] DefaultScriptReferencesLocations =
        {
            "FlubuLib",
            "BuildScript/FlubuLib",
            "BuildScripts/FlubuLib",
            "build/FlubuLib",
            "Build/FlubuLib",
            "_Build/FlubuLib",
            "_BuildScript/FlubuLib",
            "_BuildScripts/FlubuLib"
        };

        private readonly IFileWrapper _file;
        private readonly IDirectoryWrapper _directory;
        private readonly IProjectFileAnalyzer _projectFileAnalyzer;
        private readonly IScriptAnalyzer _scriptAnalyzer;
        private readonly IBuildScriptLocator _buildScriptLocator;
        private readonly INugetPackageResolver _nugetPackageResolver;

        private readonly ILogger<ScriptLoader> _log;

        public ScriptLoader(
            IFileWrapper file,
            IDirectoryWrapper directory,
            IProjectFileAnalyzer projectFileAnalyzer,
            IScriptAnalyzer scriptAnalyzer,
            IBuildScriptLocator buildScriptLocator,
            INugetPackageResolver nugetPackageResolver,
            ILogger<ScriptLoader> log)
        {
            _file = file;
            _directory = directory;
            _projectFileAnalyzer = projectFileAnalyzer;
            _scriptAnalyzer = scriptAnalyzer;
            _log = log;
            _buildScriptLocator = buildScriptLocator;
            _nugetPackageResolver = nugetPackageResolver;
        }

        /// <summary>
        /// Gets or sets whether the script is compiled and loaded for .NET Framework (flubu.exe): no DependencyContext and
        /// no AssemblyLoadContext there. Settable so tests can run that path on .NET.
        /// </summary>
        internal bool IsNetFramework { get; set; } = FlubuRuntime.IsNetFramework;

        public string GetBuildScriptAssemblyFileName(string buildScriptFileName, bool fullPath)
        {
            var assemblyFileName = Path.Combine(Path.GetDirectoryName(buildScriptFileName), "bin", Path.GetFileName(buildScriptFileName));
            assemblyFileName = Path.ChangeExtension(assemblyFileName, "dll");
            if (fullPath)
            {
                return Path.GetFullPath(assemblyFileName);
            }

            return assemblyFileName;
        }

        public async Task<IBuildScript> FindAndCreateBuildScriptInstanceAsync(CommandArguments args)
        {
            string buildScriptFilePath = _buildScriptLocator.FindBuildScript(args);
            var buildScriptAssemblyPath = GetBuildScriptAssemblyFileName(buildScriptFilePath, fullPath: false);

            List<string> code = _file.ReadAllLines(buildScriptFilePath);
            ScriptAnalyzerResult scriptAnalyzerResult = _scriptAnalyzer.Analyze(code);
            ProjectFileAnalyzerResult projectFileAnalyzerResult = _projectFileAnalyzer.Analyze(
                disableAnalysis: scriptAnalyzerResult.ScriptAttributes.Contains(ScriptConfigAttributes
                    .DisableLoadScriptReferencesAutomatically));

            ProcessConfigAttributes(scriptAnalyzerResult);
            ProcessAddedCsFilesToBuildScript(scriptAnalyzerResult, code);
            ProcessPartialBuildScriptClasses(scriptAnalyzerResult, code, buildScriptFilePath);

            // The old way (Roslyn scripting, compiled on every run) only when the script asks for it. On .NET Framework
            // (flubu.exe) the script is compiled and cached like on .NET, with .NET Framework references and an
            // AssemblyResolve handler instead of AssemblyLoadContext.
            bool oldWay = scriptAnalyzerResult.ScriptAttributes.Contains(ScriptConfigAttributes
                .CreateBuildScriptInstanceOldWayAttribute);

            if (oldWay)
            {
                var oldWayReferences = GetBuildScriptReferences(args, projectFileAnalyzerResult, scriptAnalyzerResult,
                    oldWay, buildScriptFilePath, out _);
                return await CreateBuildScriptInstanceOldWay(buildScriptFilePath, oldWayReferences, code,
                    scriptAnalyzerResult);
            }

            Assembly assembly;
            if (!scriptAnalyzerResult.ScriptAttributes.Contains(ScriptConfigAttributes.AlwaysRecompileScript))
            {
                // Checked before resolving references: a cached script only needs its runtime assemblies loaded.
                assembly = TryLoadBuildScriptFromAssembly(buildScriptAssemblyPath, buildScriptFilePath,
                    scriptAnalyzerResult, projectFileAnalyzerResult, args);

                if (assembly != null)
                {
                    return CreateBuildScriptInstance(assembly, buildScriptFilePath);
                }
            }

            var references = GetBuildScriptReferences(args, projectFileAnalyzerResult, scriptAnalyzerResult,
                oldWay, buildScriptFilePath, out var runtimeAssemblies);

            code.Insert(0, $"#line 1 \"{buildScriptFilePath}\"");
            assembly = CompileBuildScript(buildScriptAssemblyPath, buildScriptFilePath, references, string.Join("\r\n", code));
            WriteBuildScriptCacheInfo(buildScriptAssemblyPath, scriptAnalyzerResult, projectFileAnalyzerResult, runtimeAssemblies);
            return CreateBuildScriptInstance(assembly, buildScriptFilePath);
        }

        private static IBuildScript CreateBuildScriptInstance(Assembly assembly, string fileName)
        {
            TypeInfo type = assembly.DefinedTypes.FirstOrDefault(i => i.ImplementedInterfaces.Any(x => x == typeof(IBuildScript)));

            if (type == null)
            {
                throw new ScriptLoaderExcetpion($"Class in file: {fileName} must inherit from DefaultBuildScript or implement IBuildScipt interface. See getting started on https://flubucore.dotnetcore.xyz/getting-started/");
            }

            var obj = Activator.CreateInstance(type.AsType());

            var buildScript = obj as IBuildScript ?? throw new ScriptLoaderExcetpion($"Class in file: {fileName} must inherit from DefaultBuildScript or implement IBuildScipt interface. See getting started on https://flubucore.dotnetcore.xyz/getting-started/");
            return buildScript;
        }

        /// <summary>
        /// Files the script's references were resolved from besides its own sources: the NuGet restore results.
        /// </summary>
        private static List<string> GetReferenceInputFiles(ScriptAnalyzerResult scriptAnalyzerResult, ProjectFileAnalyzerResult projectFileAnalyzerResult)
        {
            var inputs = new List<string>();
            if (projectFileAnalyzerResult.HasAnyNugetReferences)
            {
                inputs.Add(NugetPackageResolver.GetProjectAssetsFile(projectFileAnalyzerResult.ProjectFileLocation));
            }
            else if (scriptAnalyzerResult.NugetPackageReferences?.Count > 0)
            {
                inputs.Add(NugetPackageResolver.DirectivesProjectAssetsFile);
            }

            return inputs;
        }

        private void WriteBuildScriptCacheInfo(string buildScriptAssemblyPath, ScriptAnalyzerResult scriptAnalyzerResult, ProjectFileAnalyzerResult projectFileAnalyzerResult, List<string> runtimeAssemblies)
        {
            try
            {
                BuildScriptCacheInfo.Create(GetReferenceInputFiles(scriptAnalyzerResult, projectFileAnalyzerResult), runtimeAssemblies)
                    .Write(buildScriptAssemblyPath);
            }
            catch (Exception e)
            {
                // Without the cache info the script is just compiled again next time.
                _log.LogDebug($"Could not write build script cache info: {e.Message}");
            }
        }

        private Assembly TryLoadBuildScriptFromAssembly(string buildScriptAssemblyPath, string buildScriptFilePath, ScriptAnalyzerResult scriptAnalyzerResult, ProjectFileAnalyzerResult projectFileAnalyzerResult, CommandArguments args)
        {
            if (!File.Exists(buildScriptAssemblyPath))
            {
                return null;
            }

            var buildScriptAssemblyModified = File.GetLastWriteTime(buildScriptAssemblyPath);
            var buildScriptFileModified = File.GetLastWriteTime(buildScriptFilePath);

            if (buildScriptFileModified > buildScriptAssemblyModified)
            {
                return null;
            }

            if (projectFileAnalyzerResult.ProjectFileFound)
            {
                var projectFileModified = File.GetLastWriteTime(projectFileAnalyzerResult.ProjectFileLocation);
                if (projectFileModified > buildScriptAssemblyModified)
                {
                    return null;
                }
            }

            List<string> csFiles = new List<string>();
            foreach (var csDirectory in scriptAnalyzerResult.CsDirectories)
            {
                if (Directory.Exists(csDirectory.Item1.path))
                {
                    var searchOption = csDirectory.Item1.includeSubDirectories
                                           ? SearchOption.AllDirectories
                                           : SearchOption.TopDirectoryOnly;

                    csFiles.AddRange(Directory.GetFiles(csDirectory.Item1.path, "*.cs", searchOption));
                }
                else
                {
                    _log.LogInformation($"Directory not found: '{csDirectory.Item1.path}'.");
                }
            }

            csFiles.AddRange(scriptAnalyzerResult.CsFiles);
            foreach (var csFile in csFiles)
            {
                if (File.Exists(csFile))
                {
                    var csFileModifiedTime = File.GetLastWriteTime(csFile);
                    if (csFileModifiedTime > buildScriptAssemblyModified)
                    {
                        return null;
                    }
                }
            }

            foreach (var partialCsFile in scriptAnalyzerResult.PartialCsFiles)
            {
                var csFileModifiedTime = File.GetLastWriteTime(partialCsFile);
                if (csFileModifiedTime > buildScriptAssemblyModified)
                {
                    return null;
                }
            }

            var cacheInfo = BuildScriptCacheInfo.Read(buildScriptAssemblyPath);
            if (cacheInfo == null)
            {
                _log.LogDebug("Recompiling build script: no cache info next to the compiled script.");
                return null;
            }

            var invalidReason = cacheInfo.GetInvalidReason();
            if (invalidReason != null)
            {
                _log.LogDebug($"Recompiling build script: {invalidReason}.");
                return null;
            }

            // FlubuLib and --assemblyDirectories folders are read on every run, as before.
            var runtimeAssemblies = cacheInfo.RuntimeAssemblies
                .Concat(FindAssemblyReferencesInDirectories(args.AssemblyDirectories).Where(x => !IsReferenceAssemblyPath(x)))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            LoadRuntimeAssemblies(runtimeAssemblies);

            return Assembly.Load(File.ReadAllBytes(buildScriptAssemblyPath), File.ReadAllBytes(Path.ChangeExtension(buildScriptAssemblyPath, "pdb")));
        }

        private Assembly CompileBuildScript(string buildScriptAssemblyPath, string buildScriptFilePath, IEnumerable<MetadataReference> references, string code)
        {
            SyntaxTree syntaxTree =
                CSharpSyntaxTree.ParseText(SourceText.From(string.Join("\r\n", code), Encoding.UTF8));
            CSharpCompilation compilation = CSharpCompilation.Create(
                Path.GetFileName(buildScriptAssemblyPath),
                syntaxTrees: new[] { syntaxTree },
                references: references,
                options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
                    .WithOptimizationLevel(OptimizationLevel.Debug)
                    .WithAssemblyIdentityComparer(IsNetFramework
                        ? DesktopAssemblyIdentityComparer.Default
                        : AssemblyIdentityComparer.Default));

            using (var dllStream = new MemoryStream())
            {
                using (var pdbStream = new MemoryStream())
                {
                    var emitOptions = new EmitOptions(false, DebugInformationFormat.PortablePdb);
                    EmitResult result = compilation.Emit(dllStream, pdbStream, options: emitOptions);

                    if (!result.Success)
                    {
                        var errorMsg = $"Csharp source code file: {buildScriptFilePath} has some compilation errors!";
                        IEnumerable<Diagnostic> failures = result.Diagnostics.Where(diagnostic =>
                            diagnostic.IsWarningAsError ||
                            diagnostic.Severity == DiagnosticSeverity.Error);
                        bool errorMsgDefined = false;
                        foreach (Diagnostic diagnostic in failures)
                        {
                            _log.LogWarning($"ScriptError:{diagnostic.Id}: {diagnostic.GetMessage()}");
                            if (errorMsgDefined)
                            {
                                break;
                            }

                            switch (diagnostic.Id)
                            {
                                case "CS0012":
                                {
                                    errorMsg = $"{errorMsg} If your script doesn't have compilation errors in VS or VSCode script is probably missing some assembly references. To resolve this issue you should see build script fundamentals, section 'Referencing other assemblies in build script': https://flubucore.dotnetcore.xyz/referencing-external-assemblies/ more details.";
                                    errorMsgDefined = true;
                                    break;
                                }

                                case "CS0246":
                                {
                                    errorMsg = $"{errorMsg} If your script doesn't have compilation errors in VS or VSCode script is probably missing some assembly references or script doesn't include some .cs files. To resolve this issue you should see build script fundamentals, section 'Referencing other assemblies in build script' and section 'Adding other .cs files to script' for more details: {Environment.NewLine} https://flubucore.dotnetcore.xyz/referencing-external-assemblies/ {Environment.NewLine} https://flubucore.dotnetcore.xyz/referencing-external-assemblies/#adding-other-cs-files-to-script";
                                    errorMsgDefined = true;
                                    break;
                                }

                                case "CS0103":
                                {
                                    errorMsgDefined = true;
                                    errorMsg = $"{errorMsg} If your script doesn't have compilation errors in VS or VSCode script probably doesn't include some .cs files. To resolve this issue you should see build script fundamentals section 'Adding other .cs files to script' for more details: https://flubucore.dotnetcore.xyz/referencing-external-assemblies/#adding-other-cs-files-to-script";
                                    break;
                                }
                            }
                        }

                        throw new ScriptLoaderExcetpion(errorMsg);
                    }

                    dllStream.Seek(0, SeekOrigin.Begin);
                    pdbStream.Seek(0, SeekOrigin.Begin);
                    Directory.CreateDirectory(Path.GetDirectoryName(buildScriptAssemblyPath));
                    var dllData = dllStream.ToArray();
                    var pdbData = pdbStream.ToArray();
                    File.WriteAllBytes(buildScriptAssemblyPath, dllData);
                    File.WriteAllBytes(Path.ChangeExtension(buildScriptAssemblyPath, "pdb"), pdbData);

                    return Assembly.Load(dllData, pdbData);
                }
            }
        }

        /// <param name="runtimeAssemblies">The assemblies loaded for the script (NuGet packages, csproj and script references),
        /// without those from assembly directories, which are read on every run; empty on .NET Framework.</param>
        private IEnumerable<MetadataReference> GetBuildScriptReferences(CommandArguments args, ProjectFileAnalyzerResult projectFileAnalyzerResult, ScriptAnalyzerResult scriptAnalyzerResult, bool oldWay, string pathToBuildScript, out List<string> runtimeAssemblies)
        {
            runtimeAssemblies = new List<string>();
            var flubuCoreAssembly = typeof(DefaultBuildScript).GetTypeInfo().Assembly;

            //// Default assemblies that should be referenced.
            //// .NET Framework has no DependencyContext for the host: it uses the same references as the old way.
            var assemblyReferences = oldWay || IsNetFramework
                ? GetBuildScriptReferencesForOldWayBuildScriptCreation()
                : GetDefaultCompileReferences();

            // Enumerate all assemblies referenced by FlubuCore
            // and provide them as references to the build script we're about to
            // compile.
            AssemblyName[] flubuReferencedAssemblies = flubuCoreAssembly.GetReferencedAssemblies();
            foreach (var referencedAssembly in flubuReferencedAssemblies)
            {
                Assembly loadedAssembly = Assembly.Load(referencedAssembly);
                if (string.IsNullOrEmpty(loadedAssembly.Location))
                    continue;

                assemblyReferences.AddOrUpdateAssemblyInfo(new AssemblyInfo
                {
                    Name = referencedAssembly.Name,
                    Version = referencedAssembly.Version,
                    FullPath = loadedAssembly.Location,
                });
            }

            assemblyReferences.AddOrUpdateAssemblyInfo(scriptAnalyzerResult.AssemblyReferences);

            assemblyReferences.AddOrUpdateAssemblyInfo(projectFileAnalyzerResult.HasAnyNugetReferences
                ? _nugetPackageResolver.ResolveNugetPackagesFromFlubuCsproj(projectFileAnalyzerResult)
                : _nugetPackageResolver.ResolveNugetPackagesFromDirectives(scriptAnalyzerResult.NugetPackageReferences, pathToBuildScript));

            AddAssemblyReferencesFromCsproj(projectFileAnalyzerResult, assemblyReferences);

            // Compute directory assembly paths once (FlubuLib dirs + user dirs)
            var directoryAssemblyPaths = FindAssemblyReferencesInDirectories(args.AssemblyDirectories);

            // Build compile references (all assemblies — both ref and implementation)
            var compileReferencePaths = assemblyReferences
                .Select(x => x.FullPath)
                .Concat(directoryAssemblyPaths)
                .Where(x => !string.IsNullOrEmpty(x))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var references = compileReferencePaths.Select(i => MetadataReference.CreateFromFile(i));

            // Runtime loading: only load explicitly added assemblies (script refs, NuGet,
            // csproj refs, FlubuLib directories). Do NOT load host DependencyContext
            // compile libraries — the runtime already manages those.
            // Also filter out ref assemblies from directories.
            runtimeAssemblies = assemblyReferences
                .Where(x => !x.IsFromDependencyContext && !string.IsNullOrEmpty(x.FullPath))
                .Where(x => !x.IsCompileOnly || !string.IsNullOrEmpty(x.RuntimePath))
                .Select(x => !string.IsNullOrEmpty(x.RuntimePath) ? x.RuntimePath : x.FullPath)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Where(File.Exists)
                .ToList();

            var runtimeLoadPaths = runtimeAssemblies
                .Concat(directoryAssemblyPaths.Where(x => !IsReferenceAssemblyPath(x)))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            LoadRuntimeAssemblies(runtimeLoadPaths);
            return references;
        }

        /// <summary>
        /// Makes the build script's assemblies loadable: on .NET they are loaded into the default AssemblyLoadContext,
        /// on .NET Framework they are loaded on demand from an AssemblyResolve handler.
        /// </summary>
        private void LoadRuntimeAssemblies(List<string> assemblyPaths)
        {
            if (IsNetFramework)
            {
                ScriptAssemblyResolver.Register(assemblyPaths);
            }
            else
            {
                LoadIntoDefaultAssemblyLoadContext(assemblyPaths);
            }
        }

        /// <summary>
        /// AssemblyLoadContext does not exist on .NET Framework: keep its use in a method of its own that is only called
        /// on .NET, so the .NET Framework runner never JIT-compiles it.
        /// </summary>
        [MethodImpl(MethodImplOptions.NoInlining)]
        private void LoadIntoDefaultAssemblyLoadContext(List<string> assemblyPaths)
        {
            foreach (var assemblyPath in assemblyPaths)
            {
                try
                {
                    AssemblyLoadContext.Default.LoadFromAssemblyPath(assemblyPath);
                }
                catch (Exception ex)
                {
                    _log.LogDebug($"Could not load assembly into ALC: '{assemblyPath}': {ex.Message}");
                }
            }
        }

        internal List<AssemblyInfo> GetDefaultCompileReferences()
        {
            var dependencyContext = DependencyContext.Default;
            if (dependencyContext == null)
            {
                throw new ScriptLoaderExcetpion(
                    "DependencyContext.Default is null. The host application must be built with " +
                    "PreserveCompilationContext=true. If running as a dotnet tool, ensure the tool " +
                    "package includes compilation references.");
            }

            var assemblyReferences = new List<AssemblyInfo>();

            // CompositeCompilationAssemblyResolver is required because
            // AppBaseCompilationAssemblyResolver alone cannot handle libraries with
            // type "reference" (dotnet/runtime#2866). The chain handles refs/ dir,
            // NuGet package cache, and reference assembly paths.
            var appBase = AppContext.BaseDirectory;
            var resolver = new CompositeCompilationAssemblyResolver(new ICompilationAssemblyResolver[]
            {
                new AppBaseCompilationAssemblyResolver(appBase),
                new ReferenceAssemblyPathResolver(),
                new PackageCompilationAssemblyResolver(),
            });

            bool resolvedAny = false;

            foreach (var compileLib in dependencyContext.CompileLibraries)
            {
                try
                {
                    var paths = compileLib.ResolveReferencePaths(resolver).ToList();
                    if (paths.Count > 0)
                    {
                        resolvedAny = true;
                    }

                    foreach (var path in paths)
                    {
                        var name = Path.GetFileNameWithoutExtension(path);
                        bool isRefAssembly = IsReferenceAssemblyPath(path)
                            || string.Equals(compileLib.Type, "reference", StringComparison.OrdinalIgnoreCase);

                        assemblyReferences.Add(new AssemblyInfo
                        {
                            Name = name,
                            FullPath = path,
                            VersionStatus = isRefAssembly ? VersionStatus.Sealed : VersionStatus.NotAvailable,
                            IsCompileOnly = isRefAssembly,
                            IsFromDependencyContext = true,
                        });
                    }
                }
                catch (Exception ex)
                {
                    _log.LogWarning(
                        $"Could not resolve compile library '{compileLib.Name}' (type={compileLib.Type}): {ex.Message}");
                }
            }

            if (!resolvedAny)
            {
                throw new ScriptLoaderExcetpion(
                    "Could not resolve any compile-time references from DependencyContext. " +
                    "Ensure the host application is built with PreserveCompilationContext=true " +
                    "and that compilation references are available at runtime.");
            }

            if (!assemblyReferences.Any(x => string.Equals(x.Name, "System.Runtime", StringComparison.OrdinalIgnoreCase)))
            {
                throw new ScriptLoaderExcetpion(
                    "System.Runtime was not found in resolved compile-time references. " +
                    "The host application's DependencyContext appears incomplete. " +
                    "Ensure PreserveCompilationContext=true is set and the application is published correctly.");
            }

            // Include FlubuCore implementation assembly if not already present
            // from DependencyContext (it will be there when FlubuCore is a project
            // reference from the host app).
            var flubuAss = typeof(DefaultBuildScript).GetTypeInfo().Assembly;
            var flubuName = flubuAss.GetName().Name;
            if (!assemblyReferences.Any(x => string.Equals(x.Name, flubuName, StringComparison.OrdinalIgnoreCase)))
            {
                assemblyReferences.Add(flubuAss.ToAssemblyInfo());
            }

            return assemblyReferences;
        }

        /// <summary>
        /// Returns true if the path is inside a ref/ or refs/ subdirectory,
        /// indicating it is a reference-only assembly (metadata, no IL bodies).
        /// </summary>
        private static bool IsReferenceAssemblyPath(string path)
        {
            var normalized = path.Replace('\\', '/');
            return normalized.Contains("/ref/") || normalized.Contains("/refs/");
        }

        internal static List<AssemblyInfo> GetDefaultReferencesLegacy()
        {
            var coreDir = Path.GetDirectoryName(typeof(object).GetTypeInfo().Assembly.Location);
            var flubuAss = typeof(DefaultBuildScript).GetTypeInfo().Assembly;
            var objAss = typeof(object).GetTypeInfo().Assembly;
            var linqAss = typeof(ILookup<string, string>).GetTypeInfo().Assembly;
#pragma warning disable SA1305 // Field names should not use Hungarian notation
            var ioAss = typeof(Stream).GetTypeInfo().Assembly;
#pragma warning restore SA1305 // Field names should not use Hungarian notation
            var linqExpAss = typeof(Expression).GetTypeInfo().Assembly;
            var reflectionAss = typeof(MethodInfo).GetTypeInfo().Assembly;
            var runtimeInteropAss = typeof(OSPlatform).GetTypeInfo().Assembly;
            var globalization = typeof(System.Globalization.CultureInfo).GetTypeInfo().Assembly;
            var security = typeof(RandomNumberGenerator).Assembly;
            var reflectionTypeExtensions = typeof(TypeExtensions).Assembly;
            List<AssemblyInfo> assemblyReferenceLocations = new List<AssemblyInfo>
            {
               new AssemblyInfo
               {
                   Name = "mscorlib",
                   FullPath = Path.Combine(coreDir, "mscorlib.dll"),
                   VersionStatus = VersionStatus.Sealed,
               },
               new AssemblyInfo
               {
                   Name = "System.Runtime",
                   FullPath = Path.Combine(coreDir, "System.Runtime.dll"),
                   VersionStatus = VersionStatus.Sealed
               },
               flubuAss.ToAssemblyInfo(),
               objAss.ToAssemblyInfo(),
               linqAss.ToAssemblyInfo(),
               ioAss.ToAssemblyInfo(),
               linqExpAss.ToAssemblyInfo(),
               reflectionAss.ToAssemblyInfo(),
               runtimeInteropAss.ToAssemblyInfo(),
               globalization.ToAssemblyInfo(),
               security.ToAssemblyInfo(),
               reflectionTypeExtensions.ToAssemblyInfo()
            };

            assemblyReferenceLocations.AddReferenceByAssemblyName("System");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Core");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Data");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Runtime.Extensions");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Runtime.InteropServices");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Collections");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.IO.FileSystem");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.IO.FileSystem.Primitives");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Reflection");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Reflection.Extensions");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Reflection.Primitives");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Text.Encoding");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Text.RegularExpressions");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Threading");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Threading.Tasks");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Threading.Tasks.Parallel");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Threading.Thread");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Globalization");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Private.Uri");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Drawing.Primitives");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Net.Primitives");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Net.WebClient");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Net.Http");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Net.Mail");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Private.Xml");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Private.CoreLib");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Text.Json");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Text.Json.Serialization");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Xml.XPath");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Xml.Serialization");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Data.Common");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.ComponentModel.Primitives");
            assemblyReferenceLocations.AddReferenceByAssemblyName("System.Net.Requests");
            assemblyReferenceLocations.AddReferenceByAssemblyName("Microsoft.CSharp");
            if (!FlubuRuntime.IsNetFramework)
            {
                var systemAss = typeof(Console).GetTypeInfo().Assembly;
                assemblyReferenceLocations.Add(systemAss.ToAssemblyInfo());
            }

            return assemblyReferenceLocations;
        }

        private List<AssemblyInfo> GetBuildScriptReferencesForOldWayBuildScriptCreation()
        {
            var coreDir = Path.GetDirectoryName(typeof(object).GetTypeInfo().Assembly.Location);
            var flubuAss = typeof(DefaultBuildScript).GetTypeInfo().Assembly;

            var objAss = typeof(object).GetTypeInfo().Assembly;
#pragma warning disable SA1305 // Field names should not use Hungarian notation
            var ioAss = typeof(File).GetTypeInfo().Assembly;
#pragma warning restore SA1305 // Field names should not use Hungarian notation
            var linqAss = typeof(ILookup<string, string>).GetTypeInfo().Assembly;
            var linqExpAss = typeof(Expression).GetTypeInfo().Assembly;
            var runtimeInteropAss = typeof(OSPlatform).GetTypeInfo().Assembly;

            List<AssemblyInfo> assemblyReferenceLocations = new List<AssemblyInfo>
            {
                new AssemblyInfo
                {
                    Name = "mscorlib",
                    FullPath = Path.Combine(coreDir, "mscorlib.dll"),
                    VersionStatus = VersionStatus.Sealed,
                },
                new AssemblyInfo
                {
                    Name = "System.Runtime",
                    FullPath = Path.Combine(coreDir, "System.Runtime.dll"),
                    VersionStatus = VersionStatus.Sealed
                },
                flubuAss.ToAssemblyInfo(),
                ioAss.ToAssemblyInfo(),
                linqAss.ToAssemblyInfo(),
                linqExpAss.ToAssemblyInfo(),
                runtimeInteropAss.ToAssemblyInfo(),
            };

            if (!FlubuRuntime.IsNetFramework)
            {
                var systemAss = typeof(Console).GetTypeInfo().Assembly;
                assemblyReferenceLocations.Add(systemAss.ToAssemblyInfo());
            }

            return assemblyReferenceLocations;
        }

        private void ProcessAddedCsFilesToBuildScript(ScriptAnalyzerResult analyzerResult, List<string> code)
        {
            List<string> csFiles = new List<string>();

            foreach (var csDirectory in analyzerResult.CsDirectories)
            {
                if (Directory.Exists(csDirectory.Item1.path))
                {
                    var searchOption = csDirectory.Item1.includeSubDirectories
                        ? SearchOption.AllDirectories
                        : SearchOption.TopDirectoryOnly;

                    csFiles.AddRange(Directory.GetFiles(csDirectory.Item1.path, "*.cs", searchOption));
                }
                else
                {
                    _log.LogInformation($"Directory not found: '{csDirectory.Item1.path}'.");
                }
            }

            csFiles.AddRange(analyzerResult.CsFiles);
            List<string> namespaces = new List<string>();
            foreach (var file in csFiles)
            {
                if (_file.Exists(file))
                {
                    _log.LogInformation($"File found: {file}");
                    List<string> additionalCode = _file.ReadAllLines(file);

                    ScriptAnalyzerResult additionalCodeAnalyzerResult = _scriptAnalyzer.Analyze(additionalCode);
                    if (additionalCodeAnalyzerResult.CsFiles.Count > 0)
                    {
                        throw new NotSupportedException("//#imp is only supported in main buildscript .cs file.");
                    }

                    namespaces.Add(additionalCodeAnalyzerResult.Namespace);

                    var usings = additionalCode.Where(
                        x =>
                            {
                                x = x.TrimStart();
                                return x.StartsWith("using");
                            });
                    analyzerResult.AssemblyReferences.AddRange(additionalCodeAnalyzerResult.AssemblyReferences);

                    code.InsertRange(1, usings);
                    code.AddRange(additionalCode.Where(x =>
                        {
                            x = x.TrimStart();
                            return !x.StartsWith("using");
                        }));
                }
                else
                {
                    _log.LogInformation($"File was not found: {file}");
                }
            }

            namespaces = namespaces.Distinct().ToList();
            foreach (var ns in namespaces)
            {
                var usng = $"using {ns};";
                code.Remove(usng);
            }
        }

        private void ProcessPartialBuildScriptClasses(ScriptAnalyzerResult analyzerResult, List<string> code, string buildScriptLocation)
        {
            if (!analyzerResult.IsPartial)
            {
                return;
            }

            var buildScriptDir = Path.GetDirectoryName(Path.GetFullPath(buildScriptLocation));
            var fileName = Path.GetFileNameWithoutExtension(buildScriptLocation);
            var scriptFiles = Directory.GetFiles(buildScriptDir, "*.cs");

            foreach (var scriptFile in scriptFiles)
            {
                if (Path.GetFileNameWithoutExtension(scriptFile).Equals(fileName, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                List<string> additionalCode = _file.ReadAllLines(scriptFile);

                ScriptAnalyzerResult additionalCodeAnalyzerResult = _scriptAnalyzer.Analyze(additionalCode);

                if (!additionalCodeAnalyzerResult.IsPartial || additionalCodeAnalyzerResult.ClassName != analyzerResult.ClassName)
                {
                    continue;
                }

                _log.LogInformation($"Loading Partial class of build script: {scriptFile}");

                var usings = additionalCode.Where(x => x.StartsWith("using"));
                analyzerResult.PartialCsFiles.Add(scriptFile);
                analyzerResult.AssemblyReferences.AddRange(additionalCodeAnalyzerResult.AssemblyReferences);
                code.InsertRange(1, usings);
                code.AddRange(additionalCode.Where(x => !x.StartsWith("using")));
            }
        }

        private List<string> FindAssemblyReferencesInDirectories(List<string> directories)
        {
            var searchDirs = new List<string>();
            if (directories != null)
            {
                searchDirs.AddRange(directories);
            }

            searchDirs.AddRange(DefaultScriptReferencesLocations);

            var assemblyLocations = new List<string>();
            foreach (var assemblyReferencesLocation in searchDirs.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                if (_directory.Exists(assemblyReferencesLocation))
                {
                    DirectoryInfo folder = new DirectoryInfo(assemblyReferencesLocation);
                    var files = folder.GetFiles("*.dll", SearchOption.AllDirectories);
                    assemblyLocations.AddRange(files.Select(x => x.FullName));
                }
            }

            return assemblyLocations;
        }

        private async Task<IBuildScript> CreateBuildScriptInstanceOldWay(string buildScriptFIlePath, IEnumerable<MetadataReference> references, List<string> code,  ScriptAnalyzerResult analyzerResult)
        {
            ScriptOptions opts = ScriptOptions.Default
                .WithEmitDebugInformation(true)
                .WithFilePath(buildScriptFIlePath)
                .WithFileEncoding(Encoding.UTF8)
                .WithReferences(references);

            Script script = CSharpScript
                .Create(string.Join("\r\n", code), opts)
                .ContinueWith(string.Format("var sc = new {0}();", analyzerResult.ClassName));

            try
            {
                ScriptState result = await script.RunAsync();

                var buildScript = result.Variables[0].Value as IBuildScript;

                if (buildScript == null)
                {
                    throw new ScriptLoaderExcetpion($"Class in file: {buildScriptFIlePath} must inherit from DefaultBuildScript or implement IBuildScipt interface. See getting started on https://github.com/flubu-core/flubu.core/wiki");
                }

                return buildScript;
            }
            catch (CompilationErrorException e)
            {
                if (e.Message.Contains("CS0234"))
                {
                    throw new ScriptLoaderExcetpion($"Csharp source code file: {buildScriptFIlePath} has some compilation errors. {e.Message}. If your script doesnt have compilation errors in VS or VSCode script is probably missing some assembly reference. To resolve this issue you should see build script fundamentals, section 'Referencing other assemblies in build script': https://github.com/flubu-core/flubu.core/wiki/2-Build-script-fundamentals#Referencing-other-assemblies-in-build-script for more details.", e);
                }

                if (e.Message.Contains("CS0246"))
                {
                    throw new ScriptLoaderExcetpion($"Csharp source code file: {buildScriptFIlePath} has some compilation errors. {e.Message}. If your script doesnt have compilation errors in VS or VSCode script is probably missing some assembly reference or script doesnt include .cs file. To resolve this issue you should see build script fundamentals, section 'Referencing other assemblies in build script' and section 'Adding other .cs files to script' for more details: {Environment.NewLine} https://github.com/flubu-core/flubu.core/wiki/2-Build-script-fundamentals#Referencing-other-assemblies-in-build-script {Environment.NewLine} https://github.com/flubu-core/flubu.core/wiki/2-Build-Script-Fundamentals#Adding-other-cs-files-to-build-script", e);
                }

                if (e.Message.Contains("CS0103"))
                {
                    throw new ScriptLoaderExcetpion($"Csharp source code file: {buildScriptFIlePath} has some compilation errors. {e.Message}. If your script doesn't have compilation errors in VS or VSCode script probably doesn't include .cs file. To resolve this issue you should see build script fundamentals section 'Adding other .cs files to script' for more details: https://github.com/flubu-core/flubu.core/wiki/2-Build-Script-Fundamentals#Adding-other-cs-files-to-build-script", e);
                }

                throw new ScriptLoaderExcetpion($"Csharp source code file: {buildScriptFIlePath} has some compilation errors. {e.Message}.", e);
            }
        }

#pragma warning disable SA1204 // Static elements should appear before instance elements
        private static void AddAssemblyReferencesFromCsproj(ProjectFileAnalyzerResult projectFileAnalyzerResult, List<AssemblyInfo> assemblyReferences)
#pragma warning restore SA1204 // Static elements should appear before instance elements
        {
            if (!projectFileAnalyzerResult.HasAnyAssemblyReferences)
            {
                return;
            }

            foreach (var reference in projectFileAnalyzerResult.AssemblyReferences)
            {
                if (!string.IsNullOrEmpty(reference.Path))
                {
                    assemblyReferences.AddOrUpdateAssemblyInfo(new AssemblyInfo
                    {
                        VersionStatus = VersionStatus.NotAvailable,
                        FullPath = reference.Path,
                        Name = reference.Name
                    });
                }
                else
                {
                    assemblyReferences.AddReferenceByAssemblyName(reference.Name);
                }
            }
        }

        private void ProcessConfigAttributes(ScriptAnalyzerResult scriptAnalyzerResult)
        {
            if (scriptAnalyzerResult.ScriptAttributes.Contains(ScriptConfigAttributes.DisableColoredLogging))
            {
                FlubuConsoleLogger.DisableColloredLogging = true;
            }
        }
    }
}