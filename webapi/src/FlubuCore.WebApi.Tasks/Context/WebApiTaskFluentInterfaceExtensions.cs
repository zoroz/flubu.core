using FlubuCore.Context.FluentInterface;
using FlubuCore.Context.FluentInterface.Interfaces;

namespace FlubuCore.Context
{
    /// <summary>
    /// Adds the web api tasks to <see cref="ITaskFluentInterface"/>, so build scripts keep using
    /// <c>context.Tasks().FlubuWebApiTasks()</c> once they reference the FlubuCore.WebApi.Tasks package.
    /// </summary>
    public static class WebApiTaskFluentInterfaceExtensions
    {
        /// <summary>
        /// Tasks for the flubu web api server: upload packages and scripts, execute scripts, get token, download and delete reports.
        /// </summary>
        /// <param name="tasks">The task fluent interface.</param>
        /// <returns>The web api task fluent interface.</returns>
        public static IWebApiFluentInterface FlubuWebApiTasks(this ITaskFluentInterface tasks)
        {
            return new WebApiFluentInterface { Context = tasks.Context };
        }
    }
}
