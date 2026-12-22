using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using FlubuCore.Context;
using FlubuCore.Context.FluentInterface;
using FlubuCore.Infrastructure;
using FlubuCore.IO.Wrappers;
using FlubuCore.Scripting;
using FlubuCore.Scripting.Analysis;
using FlubuCore.Targeting;
using FlubuCore.Tasks;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;
using Xunit;

namespace FlubuCore.Tests.Scripting
{
    public class ScriptExecutionTests
    {
        private readonly IFileWrapper _fileLoader = Substitute.For<IFileWrapper>();
        private readonly IDirectoryWrapper _directory = Substitute.For<IDirectoryWrapper>();
        private readonly IScriptAnalyzer _analyzer = Substitute.For<IScriptAnalyzer>();
        private readonly IBuildScriptLocator _scriptLocator = Substitute.For<IBuildScriptLocator>();
        private readonly ILogger<ScriptLoader> _logger = Substitute.For<ILogger<ScriptLoader>>();
        private readonly ILogger<FlubuSession> _loggerTaskSession = Substitute.For<ILogger<FlubuSession>>();
        private readonly IProjectFileAnalyzer _projectFileAnalyzer = Substitute.For<IProjectFileAnalyzer>();

        private readonly INugetPackageResolver _nugetPackageResolver = Substitute.For<INugetPackageResolver>();
        private readonly ScriptLoader _loader;

        public ScriptExecutionTests()
        {
            _projectFileAnalyzer.Analyze(Arg.Any<string>(), Arg.Any<bool>()).Returns(new ProjectFileAnalyzerResult
            {
                ProjectFileFound = false
            });

            _nugetPackageResolver
                .ResolveNugetPackagesFromDirectives(Arg.Any<List<NugetPackageReference>>(), Arg.Any<string>()).Returns(new List<AssemblyInfo>());

            _loader = new ScriptLoader(_fileLoader, _directory, _projectFileAnalyzer, _analyzer, _scriptLocator, _nugetPackageResolver, _logger);
        }

        [Fact]
        public async System.Threading.Tasks.Task LoadDefaultScript()
        {
            var scriptFileName = "e.cs";

            var asmbFileName = _loader.GetBuildScriptAssemblyFileName(scriptFileName, fullPath: false);
            if (File.Exists(asmbFileName))
            {
                File.Delete(asmbFileName);
            }

            CommandArguments args = new CommandArguments();
            _scriptLocator.FindBuildScript(args).Returns(scriptFileName);

            _fileLoader.ReadAllLines(scriptFileName)
                .Returns(new List<string>
                {
                    "using System;",
                    "using FlubuCore.Context;",
                    "using FlubuCore.Scripting;",
                    string.Empty,
                    "public class MyBuildScript : DefaultBuildScript",
                    "{",
                    "    protected override void ConfigureBuildProperties(IBuildPropertiesContext context)",
                    "    {",
                    "        System.Console.WriteLine(\"2222\");",
                    "        }",
                    string.Empty,
                    "        protected override void ConfigureTargets(ITaskContext context)",
                    "        {",
                    "            Console.WriteLine(\"2222\");",
                    "        }",
                    "    }"
                });

            _analyzer.Analyze(Arg.Any<List<string>>())
                .Returns(new ScriptAnalyzerResult() { ClassName = "MyBuildScript" });

            FlubuConfiguration configuration = new FlubuConfiguration();
            IBuildScript t = await _loader.FindAndCreateBuildScriptInstanceAsync(args);
            var provider = new ServiceCollection()
                .AddSingleton<IScriptProperties, ScriptProperties>()
                .AddSingleton<ITargetCreator, TargetCreator>()
                .AddSingleton(configuration)
                .BuildServiceProvider();

            var targetTree = new TargetTree(provider, new CommandArguments());
            t.Run(new FlubuSession(
                _loggerTaskSession,
                targetTree,
                new CommandArguments(),
                new ScriptServiceProvider(provider),
                new DotnetTaskFactory(provider),
                new FluentInterfaceFactory(provider),
                new BuildPropertiesSession(targetTree),
                new BuildServer()));
        }

        [Fact]
        public async Task LoadSimpleScript()
        {
            var scriptFileName = "e3.cs";

            var asmbFileName = _loader.GetBuildScriptAssemblyFileName(scriptFileName, fullPath: false);
            if (File.Exists(asmbFileName))
            {
                File.Delete(asmbFileName);
            }

            CommandArguments args = new CommandArguments();
            _scriptLocator.FindBuildScript(args).Returns(scriptFileName);

            _fileLoader.ReadAllLines(scriptFileName)
                .Returns(new List<string>
                {
                    "using FlubuCore.Scripting;",
                    "using System;",
                    "using FlubuCore;",
                    "using FlubuCore.Context;",
                    "using Microsoft.Extensions.DependencyInjection;",
                    "using Microsoft.Extensions.Logging;",
                    string.Empty,
                    "public class MyBuildScript : IBuildScript",
                    "{",
                    "    public int Run(IFlubuSession session)",
                    "    {",
                    "        Console.WriteLine(\"11\");",
                    "        return 0;",
                    "    }",

                    "    public void ConfigureServices(IServiceCollection services)",
                    "    {",
                    "    }",

                    "    public void Configure(IFlubuConfigurationBuilder configurationBuilder, ILoggerFactory loggerFactory)",
                    "    {",
                    "    }",
                    "}",
                });

            _analyzer.Analyze(Arg.Any<List<string>>())
                .Returns(new ScriptAnalyzerResult() { ClassName = "MyBuildScript" });

            IBuildScript t = await _loader.FindAndCreateBuildScriptInstanceAsync(args);

            FlubuConfiguration configuration = new FlubuConfiguration();
            var provider = new ServiceCollection()
                .AddSingleton<IScriptProperties, ScriptProperties>()
                .AddSingleton<ITargetCreator, TargetCreator>()
                .AddSingleton(configuration)
                .BuildServiceProvider();

            var targetTree = new TargetTree(provider, new CommandArguments());

            t.Run(new FlubuSession(
                _loggerTaskSession,
                targetTree,
                new CommandArguments(),
                new ScriptServiceProvider(provider),
                new DotnetTaskFactory(provider),
                new FluentInterfaceFactory(provider),
                new BuildPropertiesSession(targetTree),
                new BuildServer()));
        }

        [Fact]
        public async System.Threading.Tasks.Task LoadDefaultScriptWithAnotherClass()
        {
            var scriptFileName = "e2.cs";

            var asmbFileName = _loader.GetBuildScriptAssemblyFileName(scriptFileName, fullPath: false);
            if (File.Exists(asmbFileName))
            {
                File.Delete(asmbFileName);
            }

            CommandArguments args = new CommandArguments();
            _scriptLocator.FindBuildScript(args).Returns(scriptFileName);
            _fileLoader.ReadAllLines(scriptFileName)
                .Returns(new List<string>
                {
                    "using System;",
                    "using FlubuCore.Context;",
                    "using FlubuCore.Scripting;",
                    string.Empty,
                    "public class MyBuildScript : DefaultBuildScript",
                    "{",
                    "    protected override void ConfigureBuildProperties(IBuildPropertiesContext context)",
                    "    {",
                    "        System.Console.WriteLine(\"2222\");",
                    "        }",
                    string.Empty,
                    "        protected override void ConfigureTargets(ITaskContext context)",
                    "        {",
                    "            var test = new Test();",
                    "        }",
                    "    }",
                    "public class Test",
                    "{",
                    "}"
                });

            _analyzer.Analyze(Arg.Any<List<string>>())
                .Returns(new ScriptAnalyzerResult() { ClassName = "MyBuildScript" });
            FlubuConfiguration configuration = new FlubuConfiguration();
            IBuildScript t = await _loader.FindAndCreateBuildScriptInstanceAsync(args);
            var provider = new ServiceCollection()
                .AddSingleton<IScriptProperties, ScriptProperties>()
                .AddSingleton<ITargetCreator, TargetCreator>()
                .AddSingleton(configuration)
                .BuildServiceProvider();
            var targetTree = new TargetTree(provider, new CommandArguments());
            t.Run(new FlubuSession(
                _loggerTaskSession,
                targetTree,
                new CommandArguments(),
                new ScriptServiceProvider(provider),
                new DotnetTaskFactory(provider),
                new FluentInterfaceFactory(provider),
                new BuildPropertiesSession(targetTree),
                new BuildServer()));
        }
    }
}