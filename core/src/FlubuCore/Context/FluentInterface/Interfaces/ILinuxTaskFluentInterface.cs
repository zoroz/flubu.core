using FlubuCore.Tasks.Linux;

namespace FlubuCore.Context.FluentInterface.Interfaces
{
    public interface ILinuxTaskFluentInterface
    {
        /// <summary>
        /// The task context tasks are created for. Plugins (e.g. FlubuCore.Ssh.Tasks) use <see cref="ITaskContext.CreateTask{T}"/> on it.
        /// </summary>
        ITaskContext Context { get; }

        /// <summary>
        /// Run's system ctl.
        /// </summary>
        /// <param name="command"></param>
        /// <param name="service"></param>
        /// <returns></returns>
        SystemCtlTask SystemCtlTask(string command, string service);

        /// <summary>
        /// Run's system ctl on a remote host.
        /// </summary>
        /// <param name="command"></param>
        /// <param name="service"></param>
        /// <param name="host"></param>
        /// <returns></returns>
        SystemCtlTask SystemCtlTask(string command, string service, string host);
    }
}
