using FlubuCore.Context.FluentInterface;
using FlubuCore.Context.FluentInterface.Interfaces;

namespace FlubuCore.Context
{
    /// <summary>
    /// Adds the IIS tasks to <see cref="ITaskFluentInterface"/>, so build scripts keep using
    /// <c>context.Tasks().IisTasks()</c> once they reference the FlubuCore.Iis.Tasks package.
    /// </summary>
    public static class IisTaskFluentInterfaceExtensions
    {
        /// <summary>
        /// Internet information service specific tasks.
        /// </summary>
        /// <param name="tasks">The task fluent interface.</param>
        /// <returns>The IIS task fluent interface.</returns>
        public static IIisTaskFluentInterface IisTasks(this ITaskFluentInterface tasks)
        {
            return new IisTaskFluentInterface { Context = tasks.Context };
        }
    }
}
