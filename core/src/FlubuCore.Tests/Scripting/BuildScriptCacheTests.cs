using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using FlubuCore.Infrastructure;
using FlubuCore.IO.Wrappers;
using FlubuCore.Scripting;
using FlubuCore.Scripting.Analysis;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace FlubuCore.Tests.Scripting
{
    public class BuildScriptCacheTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "flubu-cache-tests-" + Guid.NewGuid().ToString("N"));

        public BuildScriptCacheTests()
        {
            Directory.CreateDirectory(_dir);
        }

        public void Dispose()
        {
            Directory.Delete(_dir, true);
        }

        [Fact]
        public void CacheInfo_RoundTrips_AndIsValidWhileNothingChanged()
        {
            var input = CreateFile("project assets.json");
            var assembly = CreateFile("My Package.dll");
            var scriptAssembly = Path.Combine(_dir, "BuildScript.dll");

            BuildScriptCacheInfo.Create(new[] { input }, new[] { assembly }).Write(scriptAssembly);
            var read = BuildScriptCacheInfo.Read(scriptAssembly);

            Assert.True(File.Exists(Path.Combine(_dir, "BuildScript.cache")));
            Assert.Equal(new[] { assembly }, read.RuntimeAssemblies);
            Assert.Null(read.GetInvalidReason());
        }

        [Fact]
        public void CacheInfo_IsInvalid_WhenAnInputChanges()
        {
            var input = CreateFile("project.assets.json");
            var info = BuildScriptCacheInfo.Create(new[] { input }, new string[0]);

            File.SetLastWriteTimeUtc(input, DateTime.UtcNow.AddMinutes(1));

            Assert.Contains("project.assets.json", info.GetInvalidReason());
        }

        [Fact]
        public void CacheInfo_IsInvalid_WhenAMissingInputAppears()
        {
            var input = Path.Combine(_dir, "project.assets.json");
            var info = BuildScriptCacheInfo.Create(new[] { input }, new string[0]);

            CreateFile("project.assets.json");

            Assert.NotNull(info.GetInvalidReason());
        }

        [Fact]
        public void CacheInfo_IsInvalid_WhenARuntimeAssemblyIsGone()
        {
            var assembly = CreateFile("Package.dll");
            var info = BuildScriptCacheInfo.Create(new string[0], new[] { assembly });

            File.Delete(assembly);

            Assert.Contains("Package.dll", info.GetInvalidReason());
        }

        [Fact]
        public void CacheInfo_IsInvalid_ForAnotherFlubuCoreBuild()
        {
            var info = BuildScriptCacheInfo.Create(new string[0], new string[0]);
            info.FlubuCore = Guid.NewGuid();

            Assert.NotNull(info.GetInvalidReason());
        }

        [Fact]
        public void CacheInfo_ReadReturnsNull_WhenMissingOrCorrupt()
        {
            var scriptAssembly = Path.Combine(_dir, "BuildScript.dll");
            Assert.Null(BuildScriptCacheInfo.Read(scriptAssembly));

            File.WriteAllText(BuildScriptCacheInfo.GetCacheFilePath(scriptAssembly), "format x");
            Assert.Null(BuildScriptCacheInfo.Read(scriptAssembly));
        }

        [Fact]
        public async Task CachedScript_SkipsReferenceResolution_UntilTheCacheInfoIsGone()
        {
            var scriptFile = Path.Combine(_dir, "BuildScript.cs");
            File.WriteAllText(scriptFile, string.Empty);
            File.SetLastWriteTimeUtc(scriptFile, DateTime.UtcNow.AddMinutes(-5));

            var file = Substitute.For<IFileWrapper>();
            file.ReadAllLines(scriptFile).Returns(_ => new List<string>
            {
                "using FlubuCore.Context;",
                "using FlubuCore.Scripting;",
                "public class CachedBuildScript : DefaultBuildScript",
                "{",
                "    protected override void ConfigureTargets(ITaskContext context) { }",
                "}",
            });

            var analyzer = Substitute.For<IScriptAnalyzer>();
            analyzer.Analyze(Arg.Any<List<string>>()).Returns(_ => new ScriptAnalyzerResult { ClassName = "CachedBuildScript" });
            var projectFileAnalyzer = Substitute.For<IProjectFileAnalyzer>();
            projectFileAnalyzer.Analyze(Arg.Any<string>(), Arg.Any<bool>()).Returns(new ProjectFileAnalyzerResult { ProjectFileFound = false });
            var locator = Substitute.For<IBuildScriptLocator>();
            locator.FindBuildScript(Arg.Any<CommandArguments>()).Returns(scriptFile);
            var nuget = Substitute.For<INugetPackageResolver>();
            nuget.ResolveNugetPackagesFromDirectives(Arg.Any<List<NugetPackageReference>>(), Arg.Any<string>()).Returns(_ => new List<AssemblyInfo>());

            var loader = new ScriptLoader(file, Substitute.For<IDirectoryWrapper>(), projectFileAnalyzer, analyzer, locator, nuget, Substitute.For<ILogger<ScriptLoader>>());
            var args = new CommandArguments();
            var scriptAssembly = loader.GetBuildScriptAssemblyFileName(scriptFile, fullPath: false);

            Assert.NotNull(await loader.FindAndCreateBuildScriptInstanceAsync(args));
            Assert.True(File.Exists(BuildScriptCacheInfo.GetCacheFilePath(scriptAssembly)));
            nuget.ReceivedWithAnyArgs(1).ResolveNugetPackagesFromDirectives(default, default);

            // Cached: no reference resolution, no compile (the assembly is not rewritten).
            var compiledAt = File.GetLastWriteTimeUtc(scriptAssembly);
            Assert.NotNull(await loader.FindAndCreateBuildScriptInstanceAsync(args));
            nuget.ReceivedWithAnyArgs(1).ResolveNugetPackagesFromDirectives(default, default);
            Assert.Equal(compiledAt, File.GetLastWriteTimeUtc(scriptAssembly));

            // A script compiled before the cache info existed (or by an older runner) is compiled again.
            File.Delete(BuildScriptCacheInfo.GetCacheFilePath(scriptAssembly));
            Assert.NotNull(await loader.FindAndCreateBuildScriptInstanceAsync(args));
            nuget.ReceivedWithAnyArgs(2).ResolveNugetPackagesFromDirectives(default, default);
        }

        private string CreateFile(string name)
        {
            var path = Path.Combine(_dir, name);
            File.WriteAllText(path, name);
            return path;
        }
    }
}
