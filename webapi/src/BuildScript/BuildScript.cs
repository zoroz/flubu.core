using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Xml.Linq;
using FlubuCore.Context;
using FlubuCore.Context.Attributes.BuildProperties;
using FlubuCore.Context.FluentInterface.Interfaces;
using FlubuCore.IO;
using FlubuCore.Scripting;
using FlubuCore.Scripting.Attributes;
using FlubuCore.Tasks.NetCore;

/// <summary>
/// Build script for FlubuCore.WebApi.slnx: the web api server, its client and model packages and the
/// FlubuCore.WebApi.Tasks plugin. FlubuCore is referenced as a NuGet package (same version as the CHANGELOG.md at the
/// repository root); unreleased versions come from the local-feed folder, filled by `flubu pack.local` in core/src.
/// </summary>
[Reference("System.Xml.Linq.XDocument, System.Xml.Linq")]
[Reference("System.Net.Http.HttpClient, System.Net.Http")]
[Reference("System.IO.Compression.ZipArchive, System.IO.Compression")]
[Reference("System.IO.Compression.ZipFileExtensions, System.IO.Compression.ZipFile")]
public class BuildScript : DefaultBuildScript
{
    private const string WebApiProject = "FlubuCore.WebApi/FlubuCore.WebApi.csproj";

    private readonly string[] _projectsToPack =
    {
        "FlubuCore.WebApi.Model",
        "FlubuCore.WebApi.Client",
        "FlubuCore.WebApi.Tasks",
    };

    [FromArg("nugetKey", "Nuget api key for publishing FlubuCore web api nuget packages.")]
    public string NugetApiKey { get; set; }

    public FullPath Output => RootDirectory.CombineWith("output");

    public string LocalFeed => Path.GetFullPath(Path.Combine(RootDirectory, "..", "..", "local-feed"));

    [ProductId] public string ProductId { get; set; } = "FlubuCore.WebApi";

    [SolutionFileName] public string SolutionFileName { get; set; } = "FlubuCore.WebApi.slnx";

    [BuildConfiguration] public string BuildConfiguration { get; set; } = "Release";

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

        var compile = context.CreateTarget("compile")
            .SetDescription("Compiles the FlubuCore.WebApi solution.")
            .AddCoreTask(x => x.UpdateNetCoreVersionTask("FlubuCore.WebApi.Model/FlubuCore.WebApi.Model.csproj", "FlubuCore.WebApi.Client/FlubuCore.WebApi.Client.csproj", "FlubuCore.WebApi.Tasks/FlubuCore.WebApi.Tasks.csproj", WebApiProject))
            .AddCoreTask(x => x.Build())
            .DependsOn(buildVersion);

        var test = context.CreateTarget("test")
            .SetDescription("Runs web api tests.")
            .AddCoreTask(x => x.Test().Project("FlubuCore.WebApi.Tests/FlubuCore.WebApi.Tests.csproj"));

        var pack = context.CreateTarget("pack")
            .SetDescription("Packs FlubuCore.WebApi.Model, FlubuCore.WebApi.Client and FlubuCore.WebApi.Tasks nuget packages.")
            .ForEach(_projectsToPack, (project, target) =>
                {
                    target.AddCoreTask(x => x.Pack()
                        .Project(project)
                        .IncludeSymbols()
                        .OutputDirectory(Output));
                })
            .DependsOn(buildVersion);

        var publishWebApi = context.CreateTarget("Publish.WebApi")
            .SetDescription("Publishes flubu web api for deployment")
            .AddCoreTask(x => x.Publish("FlubuCore.WebApi").Framework("netcoreapp3.1"))
            .AddCoreTask(x => x.Publish("FlubuCore.WebApi").Framework("net5.0"))
            .AddCoreTask(x => x.Publish("FlubuCore.WebApi").Framework("net7.0"))
            .AddCoreTask(x => x.Publish("FlubuCore.WebApi").Framework("net462").AddRuntime(Runtime.Win7X64));

        var fetchRunner = context.CreateTarget("fetch.runner")
            .SetDescription("Gets the FlubuCore.Runner package of the referenced FlubuCore version (from local-feed, else nuget.org) and copies flubu.exe, flubu.exe.config and FlubuCore.dll to the output folder.")
            .Do(FetchFlubuRunner);

        var packageWebApi = context.CreateTarget("Package.WebApi")
            .SetDescription("Packages web api into zip deployment packages.")
            .DependsOn(publishWebApi, fetchRunner)
            .AddTasks(PackageWebApi);

        var nugetPublish = context.CreateTarget("nuget.publish")
            .SetDescription("Publishes FlubuCore web api nuget packages.")
            .Do(PublishNuGetPackages)
            .DependsOn(buildVersion);

        context.CreateTarget("rebuild")
            .SetDescription("Rebuilds and tests the solution.")
            .SetAsDefault()
            .DependsOn(compile, test);

        var branch = context.BuildServers().AppVeyor().BranchName;

        context.CreateTarget("rebuild.server")
            .SetDescription("Rebuilds and tests the solution, creates web api deployment packages and publishes nuget packages.")
            .SequentialLogging(true)
            .DependsOn(compile, test, pack, packageWebApi)
            .DependsOn(nugetPublish).When((c) =>
                c.BuildServers().RunningOn == BuildServerType.AppVeyor && branch != null && branch.Contains("stable", StringComparison.OrdinalIgnoreCase));
    }

    private void PublishNuGetPackages(ITaskContext context)
    {
        var version = context.Properties.GetBuildVersion();
        var nugetVersion = version.Version.ToString(3);
        var versionQuality = version.VersionQuality;

        if (!string.IsNullOrEmpty(versionQuality))
        {
            nugetVersion = $"{nugetVersion}-{versionQuality}";
        }

        foreach (var project in _projectsToPack)
        {
            context.CoreTasks().NugetPush(Output.CombineWith($"{project}.{nugetVersion}.nupkg"))
                .DoNotFailOnError(e => { Console.WriteLine($"Failed to publish {project}. exception: {e.Message}"); })
                .ServerUrl("https://www.nuget.org/api/v2/package")
                .ApiKey(NugetApiKey)
                .Execute(context);
        }
    }

    private void FetchFlubuRunner(ITaskContext context)
    {
        var version = XDocument.Load("FlubuCore.WebApi.Tasks/FlubuCore.WebApi.Tasks.csproj")
            .Descendants("PackageReference")
            .First(x => (string)x.Attribute("Include") == "FlubuCore")
            .Attribute("Version")
            .Value;

        byte[] nupkg;
        var localPackage = Path.Combine(LocalFeed, $"FlubuCore.Runner.{version}.nupkg");
        if (File.Exists(localPackage))
        {
            context.LogInfo($"Using {localPackage}");
            nupkg = File.ReadAllBytes(localPackage);
        }
        else
        {
            var url = $"https://api.nuget.org/v3-flatcontainer/flubucore.runner/{version}/flubucore.runner.{version}.nupkg";
            context.LogInfo($"Downloading {url}");
            using (var client = new HttpClient())
            {
                nupkg = client.GetByteArrayAsync(url).GetAwaiter().GetResult();
            }
        }

        Directory.CreateDirectory(Output);
        using (var zip = new ZipArchive(new MemoryStream(nupkg)))
        {
            foreach (var fileName in new[] { "flubu.exe", "flubu.exe.config", "FlubuCore.dll" })
            {
                var entry = zip.Entries.First(e => e.FullName.Equals($"content/temp/{fileName}", StringComparison.OrdinalIgnoreCase));
                entry.ExtractToFile(Output.CombineWith(fileName), true);
            }
        }
    }

    public void PackageWebApi(ITarget target)
    {
        target.SetDescription("Prepares flubu web api deployment package.")
            .AddTask(x => x.PackageTask(Output.CombineWith("WebApiPackages\\net462"))
                .AddDirectoryToPackage(@"FlubuCore.WebApi\bin\Release\net462\win7-x64\publish", "FlubuCore.WebApi",
                    true)
                .AddDirectoryToPackage(@"FlubuCore.WebApi.Updater\bin\Release\net462", "FlubuCore.WebApi", true)
                .AddFileToPackage("Deploy\\DeployScript.cs", "")
                .AddFileToPackage("Deploy\\DeploymentConfig.json", "")
                .AddFileToPackage(Output.CombineWith("flubu.exe"), "")
                .AddFileToPackage(Output.CombineWith("flubu.exe.config"), "")
                .AddFileToPackage(Output.CombineWith("FlubuCore.dll"), "")
                .AddFileToPackage(@"..\..\tools\packages\Newtonsoft.Json\13.0.1\lib\netstandard1.3\Newtonsoft.Json.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\litedb\5.0.11\lib\netstandard2.0\LiteDB.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\litedb\5.0.11\\lib\netstandard2.0\LiteDB.dll", "")
                .AddFileToPackage(@"..\..\tools\packages\System.Reflection.TypeExtensions.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\System.Security.Cryptography.Algorithms.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\netstandard.dll", "lib")
                .DisableLogging()
                .ZipPackage("FlubuCore.WebApi-Net462", true))
            .AddTask(x => x.PackageTask(Output.CombineWith("WebApiPackages\\NetCore3.1\\Linux"))
                .AddDirectoryToPackage(@"FlubuCore.WebApi\bin\Release\netcoreapp3.1\publish", "FlubuCore.WebApi", true)
                .AddDirectoryToPackage(@"FlubuCore.WebApi.Updater\bin\Release\netcoreapp3.1", "FlubuCore.WebApi", true)
                .AddFileToPackage("Deploy\\DeploymentScript.cs", "")
                .AddFileToPackage("Deploy\\DeploymentConfig.json", "")
                .AddFileToPackage("Deploy\\NetCore3.1\\Deploy.csproj", "")
                .AddFileToPackage("Deploy\\Deploy.bat", "")
                .AddFileToPackage(@"..\..\tools\packages\Newtonsoft.Json\13.0.1\lib\netstandard1.3\Newtonsoft.Json.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\litedb\5.0.11\lib\netstandard2.0\LiteDB.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\System.Reflection.TypeExtensions.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\System.Security.Cryptography.Algorithms.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\netstandard.dll", "lib")
                .DisableLogging()
                .ZipPackage("FlubuCore.WebApi-NetCoreApp3.1-LinuxMacInstaller", true))
            .AddTask(x => x.PackageTask(Output.CombineWith("WebApiPackages\\NetCore3.1\\Windows"))
                .AddDirectoryToPackage(@"FlubuCore.WebApi\bin\Release\netcoreapp3.1\publish", "FlubuCore.WebApi", true)
                .AddDirectoryToPackage(@"FlubuCore.WebApi.Updater\bin\Release\netcoreapp3.1", "FlubuCore.WebApi", true)
                .AddFileToPackage("Deploy\\DeploymentScript.cs", "")
                .AddFileToPackage("Deploy\\DeploymentConfig.json", "")
                .AddFileToPackage("output\\flubu.exe", "")
                .AddFileToPackage("output\\flubu.exe.config", "")
                .AddFileToPackage("output\\FlubuCore.dll", "")
                .AddFileToPackage(@"..\..\tools\packages\Newtonsoft.Json\13.0.1\lib\netstandard1.3\Newtonsoft.Json.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\litedb\5.0.11\\lib\netstandard2.0\LiteDB.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\litedb\5.0.11\\lib\netstandard2.0\LiteDB.dll", "")
                .AddFileToPackage(@"..\..\tools\packages\System.Reflection.TypeExtensions.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\System.Security.Cryptography.Algorithms.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\netstandard.dll", "lib")
                .DisableLogging()
                .ZipPackage("FlubuCore.WebApi-NetCoreApp3.1-WindowsInstaller", true))
            .AddTask(x => x.PackageTask(Output.CombineWith("WebApiPackages\\Net5.0\\Linux"))
                .AddDirectoryToPackage(@"FlubuCore.WebApi\bin\Release\net5.0\publish", "FlubuCore.WebApi", true)
                .AddDirectoryToPackage(@"FlubuCore.WebApi.Updater\bin\Release\net5.0", "FlubuCore.WebApi", true)
                .AddFileToPackage("Deploy\\DeploymentScript.cs", "")
                .AddFileToPackage("Deploy\\DeploymentConfig.json", "")
                .AddFileToPackage("Deploy\\NetCore3.1\\Deploy.csproj", "")
                .AddFileToPackage("Deploy\\Deploy.bat", "")
                .AddFileToPackage(@"..\..\tools\packages\Newtonsoft.Json\13.0.1\lib\netstandard1.3\Newtonsoft.Json.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\litedb\5.0.11\lib\netstandard2.0\LiteDB.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\System.Reflection.TypeExtensions.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\System.Security.Cryptography.Algorithms.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\netstandard.dll", "lib")
                .DisableLogging()
                .ZipPackage("FlubuCore.WebApi-Net5.0-LinuxMacInstaller", true))
            .AddTask(x => x.PackageTask(Output.CombineWith("WebApiPackages\\Net5.0\\Windows"))
                .AddDirectoryToPackage(@"FlubuCore.WebApi\bin\Release\net5.0\publish", "FlubuCore.WebApi", true)
                .AddDirectoryToPackage(@"FlubuCore.WebApi.Updater\bin\Release\net5.0", "FlubuCore.WebApi", true)
                .AddFileToPackage("Deploy\\DeploymentScript.cs", "")
                .AddFileToPackage("Deploy\\DeploymentConfig.json", "")
                .AddFileToPackage("output\\flubu.exe", "")
                .AddFileToPackage("output\\flubu.exe.config", "")
                .AddFileToPackage("output\\FlubuCore.dll", "")
                .AddFileToPackage(@"..\..\tools\packages\Newtonsoft.Json\13.0.1\lib\netstandard1.3\Newtonsoft.Json.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\litedb\5.0.11\\lib\netstandard2.0\LiteDB.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\litedb\5.0.11\\lib\netstandard2.0\LiteDB.dll", "")
                .AddFileToPackage(@"..\..\tools\packages\System.Reflection.TypeExtensions.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\System.Security.Cryptography.Algorithms.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\netstandard.dll", "lib")
                .DisableLogging()
                .ZipPackage("FlubuCore.WebApi-Net5.0-WindowsInstaller", true))
            .AddTask(x => x.PackageTask(Output.CombineWith("WebApiPackages\\Net7.0\\Linux"))
                .AddDirectoryToPackage(@"FlubuCore.WebApi\bin\Release\net7.0\publish", "FlubuCore.WebApi", true)
                .AddDirectoryToPackage(@"FlubuCore.WebApi.Updater\bin\Release\net7.0", "FlubuCore.WebApi", true)
                .AddFileToPackage("Deploy\\DeploymentScript.cs", "")
                .AddFileToPackage("Deploy\\DeploymentConfig.json", "")
                .AddFileToPackage("Deploy\\NetCore3.1\\Deploy.csproj", "")
                .AddFileToPackage("Deploy\\Deploy.bat", "")
                .AddFileToPackage(@"..\..\tools\packages\Newtonsoft.Json\13.0.1\lib\netstandard1.3\Newtonsoft.Json.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\litedb\5.0.11\lib\netstandard2.0\LiteDB.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\System.Reflection.TypeExtensions.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\System.Security.Cryptography.Algorithms.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\netstandard.dll", "lib")
                .DisableLogging()
                .ZipPackage("FlubuCore.WebApi-Net7.0-LinuxMacInstaller", true))
            .AddTask(x => x.PackageTask(Output.CombineWith("WebApiPackages\\Net7.0\\Windows"))
                .AddDirectoryToPackage(@"FlubuCore.WebApi\bin\Release\net7.0\publish", "FlubuCore.WebApi", true)
                .AddDirectoryToPackage(@"FlubuCore.WebApi.Updater\bin\Release\net7.0", "FlubuCore.WebApi", true)
                .AddFileToPackage("Deploy\\DeploymentScript.cs", "")
                .AddFileToPackage("Deploy\\DeploymentConfig.json", "")
                .AddFileToPackage("output\\flubu.exe", "")
                .AddFileToPackage("output\\flubu.exe.config", "")
                .AddFileToPackage("output\\FlubuCore.dll", "")
                .AddFileToPackage(@"..\..\tools\packages\Newtonsoft.Json\13.0.1\lib\netstandard1.3\Newtonsoft.Json.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\litedb\5.0.11\\lib\netstandard2.0\LiteDB.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\litedb\5.0.11\\lib\netstandard2.0\LiteDB.dll", "")
                .AddFileToPackage(@"..\..\tools\packages\System.Reflection.TypeExtensions.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\System.Security.Cryptography.Algorithms.dll", "lib")
                .AddFileToPackage(@"..\..\tools\packages\netstandard.dll", "lib")
                .DisableLogging()
                .ZipPackage("FlubuCore.WebApi-Net7.0-WindowsInstaller", true));
    }
}
