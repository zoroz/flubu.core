using FlubuCore.Context.FluentInterface.Interfaces;
using FlubuCore.Tasks.Linux;

namespace FlubuCore.Context
{
    /// <summary>
    /// Adds the SSH tasks to <see cref="ILinuxTaskFluentInterface"/>, so build scripts keep using
    /// <c>context.CoreTasks().LinuxTasks().SshCommand(...)</c> / <c>SshCopy(...)</c> once they reference the FlubuCore.Ssh.Tasks package.
    /// </summary>
    public static class SshTaskFluentInterfaceExtensions
    {
        /// <summary>
        /// Run specified command on the remote host.
        /// </summary>
        /// <param name="linux">The linux task fluent interface.</param>
        /// <param name="host">The remote host.</param>
        /// <param name="username">The user name.</param>
        /// <param name="password">The password. When empty it is asked for on the console.</param>
        /// <returns>The task.</returns>
        public static SshCommandTask SshCommand(this ILinuxTaskFluentInterface linux, string host, string username, string password)
        {
            return linux.Context.CreateTask<SshCommandTask>(host, username, password);
        }

        /// <summary>
        /// Run specified command on the remote host. The password is asked for on the console.
        /// </summary>
        /// <param name="linux">The linux task fluent interface.</param>
        /// <param name="host">The remote host.</param>
        /// <param name="username">The user name.</param>
        /// <returns>The task.</returns>
        public static SshCommandTask SshCommand(this ILinuxTaskFluentInterface linux, string host, string username)
        {
            return linux.Context.CreateTask<SshCommandTask>(host, username);
        }

        /// <summary>
        /// Copy projects/files to the remote host.
        /// </summary>
        /// <param name="linux">The linux task fluent interface.</param>
        /// <param name="host">The remote host.</param>
        /// <param name="username">The user name.</param>
        /// <param name="password">The password. When empty it is asked for on the console.</param>
        /// <returns>The task.</returns>
        public static SshCopyTask SshCopy(this ILinuxTaskFluentInterface linux, string host, string username, string password)
        {
            return linux.Context.CreateTask<SshCopyTask>(host, username, password);
        }

        /// <summary>
        /// Copy projects/files to the remote host. The password is asked for on the console.
        /// </summary>
        /// <param name="linux">The linux task fluent interface.</param>
        /// <param name="host">The remote host.</param>
        /// <param name="username">The user name.</param>
        /// <returns>The task.</returns>
        public static SshCopyTask SshCopy(this ILinuxTaskFluentInterface linux, string host, string username)
        {
            return linux.Context.CreateTask<SshCopyTask>(host, username);
        }
    }
}
