# SimpleBuild sample

A small build script for trying out a locally built FlubuCore (11.0.0, not on nuget.org yet). It builds and runs
`src/HelloApp` and checks that the `FlubuCore.Iis.Tasks` and `FlubuCore.Ssh.Tasks` plugin packages load.

## 1. Pack FlubuCore into the local feed

From `core/src` (once, and again after every change to FlubuCore):

```sh
flubu pack.local
```

This puts FlubuCore, FlubuCore.Tool and the plugins (version 11.0.0) into the repository's `local-feed/` folder,
which this sample's `NuGet.config` lists as a package source. After repacking the same version, delete the cached
copies so restore picks up the new packages:

```sh
rm -rf ~/.nuget/packages/flubucore/11.0.0 ~/.nuget/packages/flubucore.tool \
       ~/.nuget/packages/flubucore.tool.*/11.0.0 \
       ~/.nuget/packages/flubucore.iis.tasks/11.0.0 ~/.nuget/packages/flubucore.ssh.tasks/11.0.0
```

(Windows: `%USERPROFILE%\.nuget\packages\...`.) Also delete `BuildScript/obj` and `bin` here, so the script is
restored and compiled again.

FlubuCore.Tool is a platform-specific tool: `FlubuCore.Tool` only points to a ReadyToRun-compiled
`FlubuCore.Tool.<rid>` package for your platform (`flubucore.tool.osx-arm64`, `flubucore.tool.win-x64`, ...), or to
the plain `FlubuCore.Tool.any` elsewhere. If `dotnet flubu` then says `Run "dotnet tool restore"` although restore
succeeded, the SDK's local tool cache still points to a deleted package: delete
`~/.dotnet/toolResolverCache/1/flubucore.tool` (a cache, rebuilt by `dotnet tool restore`) and restore again.

## 2a. Run with the dotnet tool (.NET 10 / 11, any OS)

`.config/dotnet-tools.json` pins FlubuCore.Tool 11.0.0 as a local tool, so it doesn't touch a globally installed flubu:

```sh
cd samples/SimpleBuild
dotnet tool restore
dotnet flubu            # default target: info, clean, build, run
dotnet flubu info       # FlubuCore version and the runtime the script runs on
dotnet flubu run -c=Debug -name=Zoro
dotnet flubu plugins    # creates (does not run) one IIS and one SSH task
dotnet flubu help
```

## 2b. Run with flubu.exe (.NET Framework 4.8, Windows)

Build the .NET Framework runner from source and run it from this folder:

```bat
dotnet build ..\..\core\src\dotnet-flubu\dotnet-flubu.csproj -c Release
..\..\core\src\dotnet-flubu\bin\Release\net48\dotnet-flubu.exe
..\..\core\src\dotnet-flubu\bin\Release\net48\dotnet-flubu.exe info
..\..\core\src\dotnet-flubu\bin\Release\net48\dotnet-flubu.exe plugins
```

`flubu info` should report `.NET Framework 4.8...` as the runtime.

## Notes

- `BuildScript/BuildScript.csproj` targets `netstandard2.0`, so its packages resolve to assemblies that both runners
  can load; the runner restores it itself and uses the nearest compatible framework.
- The script's own options (`-c`, `-name`) come from `[FromArg]` properties; `flubu help` lists them.
