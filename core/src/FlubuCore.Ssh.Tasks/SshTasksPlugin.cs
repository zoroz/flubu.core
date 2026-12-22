using FlubuCore.Scripting;
using FlubuCore.Ssh.Tasks;
using Microsoft.Extensions.DependencyInjection;

[assembly: FlubuPlugin(typeof(SshTasksPlugin))]

namespace FlubuCore.Ssh.Tasks
{
    /// <summary>
    /// Marks FlubuCore.Ssh.Tasks as a FlubuCore plugin. The SSH tasks need no registration: they only have constructors
    /// with host / user name / password arguments, so they are always created with
    /// <see cref="Context.ITaskContext.CreateTask{T}"/> (see <c>SshTaskFluentInterfaceExtensions</c>). Register services
    /// the SSH tasks need here.
    /// </summary>
    public class SshTasksPlugin : IFlubuPlugin
    {
        /// <inheritdoc />
        public void ConfigureServices(IServiceCollection services)
        {
        }
    }
}
