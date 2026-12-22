using System;
using System.Runtime.InteropServices;
using FlubuCore.Context;
using FlubuCore.Scripting;

/// <summary>
/// Sample build script for trying out a locally built FlubuCore (see README.md).
/// Run `flubu` (default target: all), `flubu info`, `flubu run -c=Debug`, `flubu plugins`.
/// </summary>
public class BuildScript : DefaultBuildScript
{
    private const string Project = "src/HelloApp/HelloApp.csproj";

    [FromArg("c", "Build configuration (Release or Debug).")]
    public string Configuration { get; set; } = "Release";

    [FromArg("name", "Name HelloApp greets.")]
    public string Name { get; set; } = "FlubuCore";

    protected override void ConfigureTargets(ITaskContext context)
    {
        var info = context.CreateTarget("info")
            .SetDescription("Shows the FlubuCore version and the runtime the script runs on.")
            .Do(LogInfo);

        var clean = context.CreateTarget("clean")
            .SetDescription("Cleans HelloApp.")
            .AddCoreTask(x => x.Clean().Project(Project).Configuration(Configuration));

        var build = context.CreateTarget("build")
            .SetDescription("Restores and builds HelloApp.")
            .AddCoreTask(x => x.Restore(Project))
            .AddCoreTask(x => x.Build(Project).Configuration(Configuration).WithArguments("--no-restore"))
            .DependsOn(clean);

        var run = context.CreateTarget("run")
            .SetDescription("Runs HelloApp and logs its output.")
            .AddTask(x => x.RunProgramTask("dotnet")
                .WithArguments("run", "--project", Project, "--no-build", "-c", Configuration, "--", Name))
            .DependsOn(build);

        context.CreateTarget("plugins")
            .SetDescription("Checks that the IIS and SSH plugin packages load: creates (does not run) one task from each.")
            .Do(CheckPlugins);

        context.CreateTarget("all")
            .SetAsDefault()
            .SetDescription("info, then build and run HelloApp.")
            .DependsOn(info, run);
    }

    private void LogInfo(ITaskContext context)
    {
        var flubuCore = typeof(DefaultBuildScript).Assembly.GetName();
        context.LogInfo($"FlubuCore {flubuCore.Version} from {typeof(DefaultBuildScript).Assembly.Location}");
        context.LogInfo($"Runtime: {RuntimeInformation.FrameworkDescription} ({RuntimeInformation.ProcessArchitecture})");
        context.LogInfo($"OS: {RuntimeInformation.OSDescription}");
        context.LogInfo($"Configuration: {Configuration}");
    }

    // The plugins target only creates the tasks to prove the plugin packages load; running them would need IIS and an SSH host.
#pragma warning disable FlubuCore_Execute_002 // Missing Execute call on task
    private void CheckPlugins(ITaskContext context)
    {
        var iis = context.Tasks().IisTasks().CreateAppPoolTask("SampleAppPool");
        context.LogInfo($"IIS plugin: created {iis.GetType().FullName}");

        var ssh = context.CoreTasks().LinuxTasks().SshCommand("localhost", "user", "password");
        context.LogInfo($"SSH plugin: created {ssh.GetType().FullName}");
    }
#pragma warning restore FlubuCore_Execute_002
}
