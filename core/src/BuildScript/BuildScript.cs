using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using FlubuCore.Commanding;
using FlubuCore.Context;
using FlubuCore.Scripting;
using FlubuCore.Context.FluentInterface.Interfaces;
using FlubuCore.IO;
using FlubuCore.Context.Attributes.BuildProperties;
using FlubuCore.Tasks.NetCore;

public class  BuildScript : DefaultBuildScript
{
    [FromArg("nugetKey", "Nuget api key for publishing Flubu nuget packages.")]
    public string NugetApiKey { get; set; }

    public FullPath Output => RootDirectory.CombineWith("Output");

    /// <summary>
    /// Local NuGet feed (repository root local-feed folder) the webapi solution restores unreleased FlubuCore packages from.
    /// </summary>
    public string LocalFeed => Path.GetFullPath(Path.Combine(RootDirectory, "..", "..", "local-feed"));

    [ProductId] public string ProductId { get; set; } = "FlubuCore";

    [SolutionFileName] public string SolutionFileName { get; set; } = "flubu.slnx";

    [BuildConfiguration] public string BuildConfiguration { get; set; } = "Release";

    private readonly List<string> _projectsToPack = new List<string>()
    {
        "FlubuCore",
        "FlubuCore.Tool",
        "FlubuCore.Iis.Tasks",
        "FlubuCore.Ssh.Tasks",
    };

    protected override void ConfigureBuildProperties(IBuildPropertiesContext context)
    {
        context.Properties.Set(DotNetBuildProps.BuildDir, "output");
    }

    protected override void ConfigureTargets(ITaskContext context)
    {
        var buildVersion = context.CreateTarget("buildVersion")
            .SetAsHidden()
            .SetDescription("Fetches flubu version from CHANGELOG.md file.")
            .AddTask(x => x.FetchBuildVersionFromFileTask()
                .ProjectVersionFileName("../../CHANGELOG.md")
                .RemovePrefix("## FlubuCore ")
                .RemovePrefix("## FlubuCore"));

        var compile = context
            .CreateTarget("compile")
            .SetDescription("Compiles the VS solution")
            .AddCoreTask(x => x.UpdateNetCoreVersionTask("FlubuCore/FlubuCore.csproj", "FlubuCore.Tests/FlubuCore.Tests.csproj", "FlubuCore.Tool/FlubuCore.Tool.csproj", "FlubuCore.Iis.Tasks/FlubuCore.Iis.Tasks.csproj", "FlubuCore.Ssh.Tasks/FlubuCore.Ssh.Tasks.csproj"))
            .AddCoreTask(x => x.Build())
            .DependsOn(buildVersion);

        var pack = context.CreateTarget("pack")
            .SetDescription("Packs flubu components for nuget publishing.")
            .ForEach(_projectsToPack, (project, target) =>
                {
                    target.AddCoreTask(x => x.Pack()
                        .Project(project)
                        .IncludeSymbols()
                        .OutputDirectory(Output));
                })
            .DependsOn(buildVersion);

        context.CreateTarget("pack.local")
            .SetDescription("Packs FlubuCore, FlubuCore.Tool and the core task plugins into the repository's local-feed folder, which the webapi solution restores from until the version is published.")
            .ForEach(_projectsToPack, (project, target) =>
                {
                    target.AddCoreTask(x => x.Pack()
                        .Project(project)
                        .OutputDirectory(LocalFeed));
                })
            .DependsOn(compile);

        var flubuRunnerMerge = context.CreateTarget("merge")
            .SetDescription("Merge's all assemblyes into .net flubu console application executable.")
            .Do(TargetMerge);

        var flubuTests = context.CreateTarget("test")
            .SetDescription("Runs all tests in solution.")
            .AddCoreTask(x => x.Test().Project("FlubuCore.Tests/FlubuCore.Tests.csproj"));

        var nugetPublish = context.CreateTarget("nuget.publish")
            .SetDescription("Publishes all FlubuCore nuget packages.")
            .Do(PublishNuGetPackage).
            DependsOn(buildVersion);

        var packageFlubuRunner = context.CreateTarget("package.FlubuRunner")
            .SetDescription("Packages FlubuCore runner into zip.")
            .Do(TargetPackageFlubuRunner);

        context.CreateTarget("rebuild")
            .SetDescription("Rebuilds the solution")
            .SetAsDefault()
            .DependsOn(compile, flubuTests);

        var branch = context.BuildServers().AppVeyor().BranchName;

        context.CreateTarget("rebuild.server")
            .SetDescription("Rebuilds the solution and publishes nuget packages.")
            .SequentialLogging(true)
            .DependsOn(compile, flubuTests)
            .DependsOn(pack)
            .DependsOnAsync(flubuRunnerMerge)
            .DependsOn(packageFlubuRunner)
            .DependsOn(nugetPublish).When((c) =>
                c.BuildServers().RunningOn == BuildServerType.AppVeyor && branch != null && branch.Contains("stable", StringComparison.OrdinalIgnoreCase));

        var compileLinux = context
            .CreateTarget("compile.linux")
            .SetDescription("Compiles the VS solution")
            .AddCoreTask(x => x.UpdateNetCoreVersionTask("FlubuCore/FlubuCore.csproj", "FlubuCore.Tests/FlubuCore.Tests.csproj", "FlubuCore.Tool/FlubuCore.Tool.csproj", "FlubuCore.Iis.Tasks/FlubuCore.Iis.Tasks.csproj", "FlubuCore.Ssh.Tasks/FlubuCore.Ssh.Tasks.csproj"))
            .AddCoreTask(x => x.Restore())
            .DependsOn(buildVersion);

        var flubuTestsLinux = context.CreateTarget("test.linux")
            .SetDescription("Runs all tests in solution.")
            .AddCoreTask(x => x.Test().Project("FlubuCore.Tests/FlubuCore.Tests.csproj").WithArguments("--filter-not-trait", "Category=OnlyWindows"));

        context.CreateTarget("rebuild.linux")
            .SetDescription("Rebuilds the solution.")
            .DependsOn(compileLinux, flubuTestsLinux);
    }

    private void TargetPackageFlubuRunner(ITaskContext context)
    {
         context.Tasks().PackageTask("output")
            .AddFileToPackage(Output.CombineWith("flubu.exe"), "flubu.runner")
            .AddFileToPackage(Output.CombineWith("flubu.exe.config"), "flubu.runner")
            .AddFileToPackage(Output.CombineWith("flubucore.dll"), "flubu.runner")
            .ZipPackage("Flubu runner", true)
            .Execute(context);
    }

    private  void PublishNuGetPackage(ITaskContext context)
    {
        var version = context.Properties.GetBuildVersion();
        var nugetVersion = version.Version.ToString(3);
        var versionQuality = version.VersionQuality;

        if (!string.IsNullOrEmpty(versionQuality))
        {
            nugetVersion = $"{nugetVersion}-{versionQuality}";
        }
        
        context.CoreTasks().NugetPush(Output.CombineWith($"FlubuCore.{nugetVersion}.nupkg"))
            .DoNotFailOnError(e => { Console.WriteLine($"Failed to publish FlubuCore. exception: {e.Message}"); })
            .ServerUrl("https://www.nuget.org/api/v2/package")
            .ApiKey(NugetApiKey).Execute(context);

        // FlubuCore.Tool is a platform-specific tool: FlubuCore.Tool.<version>.nupkg only points to the
        // FlubuCore.Tool.<rid>.<version>.nupkg packages (ToolPackageRuntimeIdentifiers in its csproj), so those go first.
        foreach (var ridPackage in Directory.GetFiles(Output.ToString(), $"FlubuCore.Tool.*.{nugetVersion}.nupkg").OrderBy(x => x))
        {
            context.CoreTasks().NugetPush(ridPackage)
                .DoNotFailOnError(e => { Console.WriteLine($"Failed to publish {Path.GetFileName(ridPackage)}. exception: {e.Message}"); })
                .ServerUrl("https://www.nuget.org/api/v2/package")
                .ApiKey(NugetApiKey).Execute(context);
        }

        context.CoreTasks().NugetPush(Output.CombineWith($"FlubuCore.Tool.{nugetVersion}.nupkg"))
            .DoNotFailOnError(e => { Console.WriteLine($"Failed to publish FlubuCore.Tool. exception: {e.Message}"); })
            .ServerUrl("https://www.nuget.org/api/v2/package")
            .ApiKey(NugetApiKey).Execute(context);

        foreach (var plugin in new[] { "FlubuCore.Iis.Tasks", "FlubuCore.Ssh.Tasks" })
        {
            context.CoreTasks().NugetPush(Output.CombineWith($"{plugin}.{nugetVersion}.nupkg"))
                .DoNotFailOnError(e => { Console.WriteLine($"Failed to publish {plugin}. exception: {e.Message}"); })
                .ServerUrl("https://www.nuget.org/api/v2/package")
                .ApiKey(NugetApiKey).Execute(context);
        }

        var task = context.Tasks().PublishNuGetPackageTask("FlubuCore.Runner", @"Nuget\FlubuCoreRunner.nuspec");
        task.NugetServerUrl("https://www.nuget.org/api/v2/package")
            .DoNotFailOnError(e => { Console.WriteLine($"Failed to publish flubu.ruuner. exception: {e}"); })
            .ForApiKeyUse(NugetApiKey)
            .Execute(context);
    }

    private void TargetMerge(ITaskContext context)
    {
        var progTask = context.Tasks().RunProgramTask(@"..\..\tools\LibZ.Tool\1.2.0\tools\libz.exe");

        progTask
            .WorkingFolder(@"dotnet-flubu\bin\Release\net48")
            .WithArguments("add")
            .WithArguments("--libz", "Assemblies.libz")
            .WithArguments("--include", "*.dll")
            .WithArguments("--exclude", "FlubuCore.dll")
            .WithArguments("--move")
            .Execute(context);

        progTask = context.Tasks().RunProgramTask(@"..\..\tools\LibZ.Tool\1.2.0\tools\libz.exe");

        progTask
            .WorkingFolder(@"dotnet-flubu\bin\Release\net48")
            .WithArguments("inject-libz")
            .WithArguments("--assembly", "dotnet-flubu.exe")
            .WithArguments("--libz", "Assemblies.libz")
            .WithArguments("--move")
            .Execute(context);

        progTask = context.Tasks().RunProgramTask(@"..\..\tools\LibZ.Tool\1.2.0\tools\libz.exe");

        progTask
            .WorkingFolder(@"dotnet-flubu\bin\Release\net48")
            .WithArguments("instrument")
            .WithArguments("--assembly", "dotnet-flubu.exe")
            .WithArguments("--libz-resources")
            .Execute(context);

        context.Tasks()
            .CopyFileTask(@"dotnet-flubu\bin\Release\net48\dotnet-flubu.exe", Output.CombineWith("flubu.exe"), true)
            .Execute(context);
        context.Tasks()
            .CopyFileTask(@"dotnet-flubu\bin\Release\net48\dotnet-flubu.exe.config", Output.CombineWith("flubu.exe.config"), true)
            .Execute(context);

        context.Tasks()
            .CopyFileTask(@"dotnet-flubu\bin\Release\net48\FlubuCore.dll", Output.CombineWith("FlubuCore.dll"), true)
            .Execute(context);
        context.Tasks()
            .CopyFileTask(@"dotnet-flubu\bin\Release\net48\\FlubuCore.xml", Output.CombineWith("FlubuCore.xml"), true)
            .Execute(context);
        context.Tasks()
            .CopyFileTask(@"dotnet-flubu\bin\Release\net48\FlubuCore.pdb", Output.CombineWith("FlubuCore.pdb"), true)
            .Execute(context);
    }
}
