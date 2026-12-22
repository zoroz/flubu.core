You can write your own tasks for flubu and extend flubu fluent interface with them.

When fluent interface will be extended with your custom task you could simply add it to the target or execute it with Do task with the following example code:

```c# 
public class BuildScript : DefaultBuildScript
{
    protected override void ConfigureTargets(ITaskContext context)
    {
        context.CreateTarget("FlubuPlugin.Example")
           .SetAsDefault()
           .Do(DoPluginExample);

       context.CreateTarget("FlubuPlugin.Example2")
           .AddTask(x => x.ExampleFlubuPluginTask());
    }

   private void DoPluginExample(ITaskContext context)
   {
       context.Tasks().ExampleFlubuPluginTask()
           .Message("some example message from plugin").Execute(context);
   }
}
```
### **How to create your own task plugin**
* Create new project in vs FlubuCore.{PluginName}
* Add FlubuCore nuget package to project.
* Add task and implement it. Following code shows implementation of example flubu plugin task.

```c#    
public class ExampleFlubuPluginTask : TaskBase<int, ExampleFlubuPluginTask>
{
    private string _message;

    protected override string Description { get; set; }

    public ExampleFlubuPluginTask Message(string message)
    {
        _message = message;
        return this;
    }

    protected override int DoExecute(ITaskContextInternal context)
    {
        //// write task logic here.
        context.LogInfo(!string.IsNullOrEmpty(_message) ? _message : "Just some dummy code");

        return 0;
    }
}
```

* Then you need to write an extension method to add the task to flubu fluent interface. Extension method for our example task:

```C#
using FlubuCore.PluginExample;

namespace FlubuCore.Context.FluentInterface.Interfaces
{
   public static class TaskFluentInterfaceExtension
    {
        public static ExampleFlubuPluginTask ExampleFlubuPluginTask(this ITaskFluentInterface flubu)
        {
            return new ExampleFlubuPluginTask();
        }
    }
}
```

* It is recommended that you add task to ICoreTaskFluentInterface or  ITaskFluentInterface

* We would be very glad if you add your plugin to the nuget repository. It would be great if the plugin name would start 
  with FlubuCore so others can find it.

* you can see whole example plugin code [here](https://github.com/flubu-core/examples/tree/master/FlubuCustomTaskPluginAndLoadAssembliesFromDirectoryExample)
 
### **Using FlubuCore services in plugin tasks (dependency injection)**

Plugin tasks can get services from FlubuCore's dependency injection container through their constructor, the same way built-in tasks do.
Create the task with `Context.CreateTask<T>()` in the extension method instead of `new`: constructor parameters that are registered in the container are injected, the remaining ones are taken from the arguments you pass. The task type itself doesn't have to be registered.

```c#
public class ExampleFlubuPluginTask : TaskBase<int, ExampleFlubuPluginTask>
{
    private readonly IHttpClientFactory _httpClientFactory; // FlubuCore service
    private readonly IMyPluginService _myService;          // plugin service, see below
    private readonly string _message;                      // passed by the extension method

    public ExampleFlubuPluginTask(IHttpClientFactory httpClientFactory, IMyPluginService myService, string message)
    {
        ...
    }
}

namespace FlubuCore.Context.FluentInterface.Interfaces
{
   public static class TaskFluentInterfaceExtension
   {
        public static ExampleFlubuPluginTask ExampleFlubuPluginTask(this ITaskFluentInterface flubu, string message)
        {
            return flubu.Context.CreateTask<ExampleFlubuPluginTask>(message);
        }
   }
}
```

To register the plugin's own services, implement `IFlubuPlugin` and declare it with an assembly attribute. FlubuCore finds it in every plugin loaded with the build script (csproj reference, `[NugetPackage]`, `[Assembly]`, FlubuLib directory or the `-ass` option) and calls it before the build script's `ConfigureServices`, so a script can still replace any registration of the plugin.

```c#
[assembly: FlubuPlugin(typeof(ExamplePlugin))]

public class ExamplePlugin : IFlubuPlugin
{
    public void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<IMyPluginService, MyPluginService>();
    }
}
```

!!! Note
    `Context.CreateTask` and `IFlubuPlugin` require a FlubuCore runner that supports them; older runners fail with `MissingMethodException`. Plugin services are registered by the flubu runner (`flubu`, `dotnet flubu`); the web api does not call `IFlubuPlugin.ConfigureServices`.
