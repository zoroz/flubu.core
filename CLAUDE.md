# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## What this is

FlubuCore ("Fluent Builder Core") is a cross-platform build/deployment automation system: users write build scripts in C# (a class deriving from `DefaultBuildScript`) using a fluent API, and a FlubuCore runner compiles the script with Roslyn and executes the requested targets. The repo is self-hosting: FlubuCore is built with a FlubuCore build script.

The code is split into independent parts, each with its own `src/` folder, solution and build script (`src/Build.csproj` + `src/BuildScript/BuildScript.cs`):

| Folder | Solution | Contents |
|---|---|---|
| `core/src` | `flubu.slnx` | `FlubuCore`, runner (`dotnet-flubu`, `FlubuCore.Tool`), task plugins `FlubuCore.Iis.Tasks` / `FlubuCore.Ssh.Tasks`, `FlubuCore.ConsoleTestApp`, tests, VS extension |
| `webapi/src` | `FlubuCore.WebApi.slnx` | `FlubuCore.WebApi` (server), `FlubuCore.WebApi.Client` / `.Model`, `FlubuCore.WebApi.Tasks` (plugin), `FlubuCore.LiteDb`, `.Updater`, `.Tests`, `Deploy` |
| `analyzers/src` | `FlubuCore.Analyzers.slnx` | `FlubuCore.Analyzers`, `.Tests` |
| `template/src` | `BuildScript.slnx` | `dotnet new` template (`FlubuCore.Template.nuspec`, packed by hand with the bundled `NuGet.exe`); its `BuildScript.csproj` (`netstandard2.0`, `FlubuCore` + `FlubuCore.Analyzers`) should match `samples/SimpleBuild`, and its versions are bumped by hand with each release |

Solutions use the XML `.slnx` format (needs .NET SDK 9.0.200+ / Visual Studio 17.13+ / a current Rider); add projects with `dotnet sln <file>.slnx add <project>`. The `.sln` files under `core/src/FlubuCore.Tests/TestData` are test inputs for FlubuCore's solution parser, not solutions to open.

`tools/` at the root holds checked-in third-party binaries shared by the parts: `LibZ.Tool` (core's `merge` target), the VS Task Runner SDK dll (`Flubu.VisualStudio`), coverage tools, and `tools/packages/` (DLLs bundled into the WebApi deployment zips). Exception: `core/src/packages/NuGet.CommandLine.4.4.1` must stay where it is, because FlubuCore's `NuGetCmdLineTask` (used by `PublishNuGetPackageTask` to publish `FlubuCore.Runner`) looks for `packages/NuGet.CommandLine.*` relative to the working directory.

The parts never reference each other's projects; they depend on each other only through NuGet packages:
- `webapi` references the `FlubuCore` package (fixed version in `FlubuCore.WebApi.Tasks.csproj` and `Deploy.csproj`; the server gets it through the Tasks project), kept equal to the version in the root `CHANGELOG.md`. FlubuCore doesn't depend on anything in `webapi`. Before a FlubuCore version is on nuget.org, `flubu pack.local` in `core/src` packs `FlubuCore` / `FlubuCore.Tool` into the git-ignored root `local-feed/` folder, which `webapi/src/NuGet.config` lists as a package source. After repacking the same version, delete `~/.nuget/packages/flubucore/<version>` (and `flubucore.tool`, `flubucore.tool.<rid>`, `flubucore.iis.tasks`, `flubucore.ssh.tasks`) so restore picks up the new packages; `samples/SimpleBuild/README.md` has the commands.

`docs/` + `mkdocs.yml` is the documentation site (`docs/en`, `docs/zh`).

## Build and test

Run build commands from the part's `src/` folder (core, webapi, analyzers); they need a flubu runner compatible with the `FlubuCore` version in that part's `Build.csproj` (currently 10.1.0: `dotnet tool install --global FlubuCore.Tool --version 10.1.0`; the CI configs still install 5.1.8). Every part has `rebuild` (default: compile + tests), `compile`, `test`.

- `core/src`: `flubu rebuild` (Windows) / `flubu rebuild.linux` (restore, tests excluding `Category=OnlyWindows`, package dotnet-flubu), `compile.linux`, `test.linux`, `pack`, `pack.local` (FlubuCore + FlubuCore.Tool into `local-feed/`), `merge` (net462 single-exe runner, Windows), `rebuild.server` (CI: everything + publish on AppVeyor `stable` branches)
- `webapi/src`: `pack` (Model, Client, Tasks packages), `Publish.WebApi`, `fetch.runner` (takes `FlubuCore.Runner` of the referenced FlubuCore version from `local-feed/` or nuget.org for `flubu.exe` / `FlubuCore.dll`), `Package.WebApi` (deployment zips), `nuget.publish`, `rebuild.server`
- `analyzers/src`: `pack`, `pack.local` (into `local-feed/`), `nuget.publish` (version = `PackageVersion` in `FlubuCore.Analyzers.csproj`; the csproj has `GeneratePackageOnBuild`, so plain `dotnet pack` packs the existing `bin/Release` output without building: the pack targets depend on `compile`)
- Add `--nd` (no dependencies) to run just one target, as CI does: `flubu buildVersion --nd`, then `flubu compile.linux --nd`, etc.
- Build scripts get only a default set of assembly references; for other framework assemblies (e.g. `System.Net.Http`, `System.IO.Compression`) add `[Reference("Type, Assembly")]` on the script class, as the webapi script does. Don't add one for an assembly the runner already references (since 10.1.0 that includes `System.Xml.Linq`): the duplicate makes its types ambiguous (CS0433).

Plain dotnet CLI also works for day-to-day work:

```sh
cd core/src
dotnet build flubu.slnx
dotnet test --project FlubuCore.Tests/FlubuCore.Tests.csproj --filter-not-trait "Category=OnlyWindows"   # on non-Windows
dotnet test --project FlubuCore.Tests/FlubuCore.Tests.csproj --filter-class "*TargetCreatorTests"
```

Test projects (xUnit v3 on Microsoft.Testing.Platform, NSubstitute with NSubstitute.Analyzers; mixing an argument matcher with a literal that is its type's default (e.g. `null` next to `Arg.Any<string>()`) makes NSubstitute misplace the matcher, so use `Arg.Is<T>(x => x == null)` there, and collection arguments compare by reference, so match them with `Arg.Is<IEnumerable<T>>(x => x.SequenceEqual(...))`; the root `global.json` switches `dotnet test` to the MTP runner, so use `--project` and the xUnit filter options `--filter-class` / `--filter-method` / `--filter-trait` / `--filter-not-trait`, not VSTest `--filter` expressions; tests are `async Task`, never `async void`): `FlubuCore.Tests` (core), `FlubuCore.WebApi.Tests` (webapi), `FlubuCore.Analyzers.Tests` (analyzers). Tests that only work on Windows are marked `[Trait("Category", "OnlyWindows")]`.

`FlubuCore` targets only `netstandard2.0`; code that must differ on the .NET Framework runner (`flubu.exe`: .NET Framework compile references, no DependencyContext, no `AssemblyLoadContext`) checks `FlubuRuntime.IsNetFramework` at runtime instead of `#if`, and .NET-only APIs such as `AssemblyLoadContext` stay in separate `NoInlining` methods so .NET Framework never JIT-compiles them; the plugins (`FlubuCore.Iis.Tasks`, `FlubuCore.Ssh.Tasks`, `FlubuCore.WebApi.Tasks`), `FlubuCore.WebApi.Client` and `FlubuCore.LiteDb` are `netstandard2.0` only; `dotnet-flubu` is `net48`; .NET Framework below 4.8 is not supported; `FlubuCore.Tool` is `net10.0;net11.0` and a platform-specific tool package (`ToolPackageRuntimeIdentifiers`, .NET 10 SDK): `dotnet pack` produces the pointer package `FlubuCore.Tool`, one ReadyToRun `FlubuCore.Tool.<rid>` package per runtime (about half the script compile time) and a plain-IL `FlubuCore.Tool.any` fallback, and `nuget.publish` pushes the `<rid>` packages before the pointer; add a new runtime to `RuntimeIdentifiers` in its csproj; `FlubuCore.WebApi.Updater` is `net48;net10.0;net11.0`; the WebApi server, `FlubuCore.ConsoleTestApp` and the test projects are `net11.0` (needs the .NET 11 SDK), and the WebApi deployment zips are built for `net11.0`. `Build.csproj` files and `Deploy` are still `netcoreapp3.1`.

StyleCop.Analyzers is enabled in `FlubuCore` and `FlubuCore.Tests` (each part has its own copy of `stylecop.ruleset` / `stylecop.json` in its `src/`): follow the existing style (`_camelCase` private fields, no `this.` prefix, camelCase tuple element names). Each part's `stylecop.json` (linked into every StyleCop project as `AdditionalFiles`) sets `tupleElementNameCasing` to camelCase; tuple elements on public API are read by name in build scripts, so don't rename them.

## Versioning and release

- Core: the version is read from the first `## FlubuCore X.Y.Z.W` heading in the root `CHANGELOG.md` (`buildVersion` target), and `UpdateNetCoreVersionTask` writes it into the core csproj files during `compile`. A release = add a new top section to `CHANGELOG.md`. `core/src/FlubuCore.ProjectVersion.txt` is obsolete.
- WebApi (`FlubuCore.WebApi*` incl. Client, Model, Tasks) uses the same `CHANGELOG.md` version: the webapi script's `compile` writes it into those csproj files. Bump the `FlubuCore` package version in the webapi csproj files with it.
- Analyzers are versioned in `FlubuCore.Analyzers.csproj` (`PackageVersion`) and are not touched by `buildVersion`.
- Core NuGet publishing (`nuget.publish`) is part of core's `rebuild.server`, and runs only on AppVeyor on a branch containing `stable`. Don't run `nuget.publish` or deploy targets locally unless explicitly asked.
- CI configs (`.github/workflows/dotnetcore.yml`, `appveyor.yml`, `azure-pipelines.yml`, `.travis.yml`) are generated by FlubuCore's CI-generation feature (see the header in each); change the generating options rather than only hand-editing them. They currently build only `core/src`.

## Architecture

### Projects

- `FlubuCore`: the core library and NuGet package; the pipeline and task sections below are about it (`core/src/FlubuCore`).
- Runner: `FlubuCore/FlubuEntryPoint.cs` sets up DI, analyzes and compiles the script, then hands off to `ICommandExecutor`. `dotnet-flubu` (net48 exe) and `FlubuCore.Tool` (dotnet tool, `flubu` command) are thin `Program.cs` wrappers around it.
- `FlubuCore.WebApi` (+ `.Updater`, `FlubuCore.LiteDb`, in `webapi/`): a web API for remotely uploading and running build/deploy scripts. It runs scripts in-process with the FlubuCore package version it references and registers its own DI (`AddCoreComponentsForWebApi`, incl. the web api task services). `FlubuCore.WebApi.Client` / `.Model` are the HTTP client and DTOs.
- `FlubuCore.WebApi.Tasks` (in `webapi/`): plugin package with the web api tasks (`context.Tasks().FlubuWebApiTasks()`, an extension method in namespace `FlubuCore.Context`; task namespaces `FlubuCore.Tasks.FlubuWebApi` as before they left core in 11.0). `WebApiTasksPlugin` registers its services; tests in `FlubuCore.WebApi.Tests/TasksTests`.
- `FlubuCore.Analyzers` (in `analyzers/`): Roslyn analyzers that validate build-script usage (e.g. attributes on script properties). Nothing in the repo references the analyzers project: build scripts get them as the `FlubuCore.Analyzers` NuGet package referenced directly in the script csproj (`PrivateAssets="all"`, as in the `dotnet new` template and `samples/SimpleBuild`); FlubuCore itself doesn't depend on it (since 11.0). The runner skips such asset-less packages when it resolves the script csproj's references.
- Generated task wrappers: files with an `// <auto-generated />` header (e.g. `core/src/FlubuCore/Tasks/Docker/*`) came from the Scripty-based `FlubuCore.TaskGenerator`, retired in 11.0 (in git history before that). They are now maintained by hand; the classes are `partial`, so put hand-written additions in a separate file.
- `template/src`: the `dotnet new` template package for a new build script. `webapi/src/Deploy/`: deployment script bundled into the WebApi packages. `Flubu.VisualStudio`: VS Task Runner extension (legacy, net452).

### Script execution pipeline (`FlubuCore/Scripting`, `FlubuCore/Commanding`)

1. `FlubuCommandParser` parses the CLI arguments into `CommandArguments`, merged with `flubusettings.json` / `.flubu` config (`FlubuConfigurationProvider`).
2. `BuildScriptLocator` finds the script (default locations such as `BuildScript/BuildScript.cs`, `Build/BuildScript.cs`, or from the `.flubu` file).
3. `ScriptLoader` + `ScriptAnalyzer` (`Scripting/Analysis/Processors`) preprocess the script source: they resolve `[Reference]`, `[NugetPackage]`, `[Include]`, `[Assembly]` attributes/directives, and `ProjectFileAnalyzer` pulls package/assembly references from the script's csproj (`NugetPackageResolver` restores NuGet references). The script is then compiled with Roslyn and the result is cached in `bin/` next to the script (`<script>.dll`/`.pdb` plus `<script>.cache`, `BuildScriptCacheInfo`). The cache is checked before any references are resolved: it is reused while the script, its csproj and included `.cs` files are older than the dll and the `.cache` file still matches (same FlubuCore build, unchanged `project.assets.json`, runtime assemblies present); a cached run then only loads the assemblies listed in `.cache`. Keep that check cheap: it runs on every invocation (no JSON serializer, no NuGet/Roslyn types). The .NET Framework runner (`flubu.exe`) uses the same cache: it compiles against the .NET Framework reference list (`GetBuildScriptReferencesForOldWayBuildScriptCreation`, there is no DependencyContext) with `DesktopAssemblyIdentityComparer`, and resolves the script's assemblies through `ScriptAssemblyResolver` (an `AppDomain.AssemblyResolve` handler) instead of `AssemblyLoadContext`; `ScriptLoader.IsNetFramework` is settable so tests run that path on .NET. Only scripts with `[CreateBuildScriptInstanceOldWay]` are still compiled with Roslyn scripting on every run.
4. `CommandExecutor` (or `CommandExecutorInteractive` for `-i` interactive mode) creates the `IBuildScript` instance and calls `Run`. `DefaultBuildScript` sets script properties from args/config/env (`[FromArg]` etc., `ScriptProperties`), calls `ConfigureBuildProperties` and `ConfigureTargets`, and creates targets from `[Target]`-attributed methods via `TargetCreator`.
5. Internal commands that aren't script targets (`flubu setup`, `flubu new`, ...) are handled by `Commanding/Internal/InternalCommandExecutor*.cs`.

### Targets and tasks

- `Targeting/TargetTree` holds all targets and runs them with their dependencies (sync or `DependsOnAsync`); `Target` is an ordered list of tasks/task groups with `When` conditions, `ForEach`, `Must`, etc.
- The fluent API is in `Context/FluentInterface`: `context.CreateTarget(...)` returns a `TargetFluentInterface`; `AddTask(x => x.…)` exposes `TaskFluentInterface` (general tasks), and `AddCoreTask(x => x.…)` exposes `CoreTaskFluentInterface` (dotnet CLI tasks), plus `Docker`, `Git`, `Linux`, `Tools` sub-interfaces (`IisTasks()` and the SSH methods on `LinuxTasks()` are extension methods from the plugin projects). To add a new task you write the task class and also add a factory method on the matching fluent interface (and its `I…FluentInterface`).
- All tasks derive from `TaskBase<TResult, TTask>` (`Tasks/TaskBase.cs`), which provides retry, `DoNotFailOnError`, `When`, logging, and `ExecuteVoid`/`DoExecute` hooks. Tasks that call an executable derive from `ExternalProcessTaskBase` (`Tasks/Process`), which handles the argument list, `WithArguments`, working folder and `LogLevel`. Task classes are created through DI (`ITaskFactory`), not `new`, when used from the fluent interface.
- `ITaskContext` (`Context/TaskContext*.cs`) is what scripts receive: build properties (`BuildProps`, `DotNetBuildProps`), logging, `BuildSystems()` for CI-server detection (`BuildServers/`), and access to the fluent interfaces.
- `BuildServers/Configurations` implements CI config generation (`--ci=...`) for Jenkins, Azure Pipelines, GitHub Actions, AppVeyor and Travis.
- `Templating/` implements `flubu new` templates (`IFlubuTemplate`, template replacement token tasks).

Plugins (tasks in other assemblies/NuGet packages, see `docs/en/write-plugins.md`) add extension methods on `ITaskFluentInterface` / `ICoreTaskFluentInterface` and create tasks with `flubu.Context.CreateTask<T>(args)` (`ITaskContext.CreateTask`, constructor parameters resolved with `ActivatorUtilities`). A plugin registers its services with `[assembly: FlubuPlugin(typeof(X))]` + `IFlubuPlugin`; `FlubuPluginLoader.AddFlubuPlugins` (called from `FlubuEntryPoint` before the script's `ConfigureServices`) finds them in the assemblies referenced/loaded with the script. Only the runner calls it; `FlubuEngine` and the WebApi server don't. In-repo plugins: `FlubuCore.Iis.Tasks`, `FlubuCore.Ssh.Tasks` (core, project reference to FlubuCore, packed with core; `FlubuCore.Tests` references them and `FlubuTestBase` registers both; `SshTasksPlugin` registers nothing because the SSH tasks are only created with constructor arguments) and `FlubuCore.WebApi.Tasks` (webapi). A new project folder under `core/src` must also be added to the `Remove` lists in `core/src/Build.csproj`, which otherwise compiles every `.cs` file into the build script project.

DI registrations are in `FlubuCore/Infrastructure/InstallerExtensions.cs` (`AddCoreComponents`, `AddTasks`, `AddScriptAnalyzers`, ...); update them when adding a service or task.

## Conventions

- Add a line to the top (unreleased) section of `CHANGELOG.md` for user-visible changes; external contributors are credited as `(name)` at the start of the line.
- The project must stay cross-platform (Windows, Linux, macOS); mark Windows-only tests with the `OnlyWindows` category.
- Changes visible to script authors usually also need a docs update in `docs/en` (and ideally `docs/zh`).
