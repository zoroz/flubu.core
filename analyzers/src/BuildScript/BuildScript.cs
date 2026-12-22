using System.Linq;
using System.Xml.Linq;
using FlubuCore.Context;
using FlubuCore.Context.Attributes.BuildProperties;
using FlubuCore.IO;
using FlubuCore.Scripting;
using FlubuCore.Scripting.Attributes;

/// <summary>
/// Build script for FlubuCore.Analyzers.slnx. The analyzers are versioned (PackageVersion in FlubuCore.Analyzers.csproj)
/// and published independently of FlubuCore; build scripts reference the FlubuCore.Analyzers NuGet package directly.
/// </summary>
public class BuildScript : DefaultBuildScript
{
    private const string AnalyzersProject = "FlubuCore.Analyzers/FlubuCore.Analyzers.csproj";

    [FromArg("nugetKey", "Nuget api key for publishing FlubuCore.Analyzers nuget package.")]
    public string NugetApiKey { get; set; }

    public FullPath Output => RootDirectory.CombineWith("output");

    [SolutionFileName] public string SolutionFileName { get; set; } = "FlubuCore.Analyzers.slnx";

    [BuildConfiguration] public string BuildConfiguration { get; set; } = "Release";

    protected override void ConfigureTargets(ITaskContext context)
    {
        var compile = context.CreateTarget("compile")
            .SetDescription("Compiles the FlubuCore.Analyzers solution.")
            .AddCoreTask(x => x.Build());

        var test = context.CreateTarget("test")
            .SetDescription("Runs FlubuCore.Analyzers tests.")
            .AddCoreTask(x => x.Test().Project("FlubuCore.Analyzers.Tests/FlubuCore.Analyzers.Tests.csproj"));

        // GeneratePackageOnBuild in the csproj makes `dotnet pack` pack the existing build output without building,
        // so the pack targets depend on compile.
        var pack = context.CreateTarget("pack")
            .SetDescription("Packs FlubuCore.Analyzers nuget package.")
            .DependsOn(compile)
            .AddCoreTask(x => x.Pack()
                .Project(AnalyzersProject)
                .OutputDirectory(Output));

        context.CreateTarget("pack.local")
            .SetDescription("Packs FlubuCore.Analyzers into the repository's local-feed folder, for build script projects to restore before the version is published.")
            .DependsOn(compile)
            .AddCoreTask(x => x.Pack()
                .Project(AnalyzersProject)
                .OutputDirectory(RootDirectory.CombineWith("../../local-feed")));

        context.CreateTarget("rebuild")
            .SetDescription("Rebuilds and tests the solution.")
            .SetAsDefault()
            .DependsOn(compile, test);

        context.CreateTarget("nuget.publish")
            .SetDescription("Packs and publishes FlubuCore.Analyzers nuget package.")
            .DependsOn(compile, test, pack)
            .Do(PublishNuGetPackage);
    }

    private void PublishNuGetPackage(ITaskContext context)
    {
        var version = XDocument.Load(AnalyzersProject)
            .Descendants("PackageVersion")
            .First()
            .Value;

        // NuGet normalizes a zero fourth version part away (1.0.4.0 -> 1.0.4).
        var parts = version.Split('.');
        if (parts.Length == 4 && parts[3] == "0")
        {
            version = string.Join(".", parts.Take(3));
        }

        context.CoreTasks().NugetPush(Output.CombineWith($"FlubuCore.Analyzers.{version}.nupkg"))
            .ServerUrl("https://www.nuget.org/api/v2/package")
            .ApiKey(NugetApiKey)
            .Execute(context);
    }
}
