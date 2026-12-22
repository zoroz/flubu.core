using System.Drawing;
using FlubuCore.Context.FluentInterface.Interfaces;
using FlubuCore.Tasks;

namespace FlubuCore.Context
{
    public interface ITaskContext : IBuildPropertiesContext
    {
        /// <summary>
        /// Fluent interface for creating .net core tasks.
        /// </summary>
        /// <returns></returns>
        ICoreTaskFluentInterface CoreTasks();

        /// <summary>
        /// Fluent interface for creating tasks.
        /// </summary>
        /// <returns></returns>
        ITaskFluentInterface Tasks();

        /// <summary>
        /// Fluent interface for target creation. It creates The target and Add's it to the TargetTree.
        /// </summary>
        /// <param name="name">The target name.</param>
        /// <returns></returns>
        ITarget CreateTarget(string name);

        /// <summary>
        /// Interaction with various build servers(continous integration / continous delivery servers).
        /// </summary>
        /// <returns></returns>
        IBuildServer BuildServers();

        /// <summary>
        /// Creates a new task instance. Constructor parameters are resolved from FlubuCore's dependency injection container,
        /// the remaining ones are filled with <paramref name="constructorArgs"/>. The task type itself doesn't have to be registered.
        /// Plugins use it (through <see cref="ITaskFluentInterface.Context"/>) to create tasks that need FlubuCore or plugin services.
        /// </summary>
        /// <typeparam name="T">The task type.</typeparam>
        /// <param name="constructorArgs">Constructor arguments that are not resolved from the container.</param>
        /// <returns>The new task instance.</returns>
        T CreateTask<T>(params object[] constructorArgs)
            where T : ITask;

        void LogInfo(string message);

        void LogInfo(string message, Color foregroundColor);

        void LogError(string message);

        void LogError(string message, Color foregroundColor);
    }
}
