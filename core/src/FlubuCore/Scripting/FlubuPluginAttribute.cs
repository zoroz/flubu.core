using System;

namespace FlubuCore.Scripting
{
    /// <summary>
    /// Marks an assembly as a FlubuCore plugin: <c>[assembly: FlubuPlugin(typeof(MyPlugin))]</c>.
    /// The plugin type must implement <see cref="IFlubuPlugin"/> and have a public parameterless constructor.
    /// </summary>
    [AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
    public sealed class FlubuPluginAttribute : Attribute
    {
        public FlubuPluginAttribute(Type pluginType)
        {
            PluginType = pluginType;
        }

        public Type PluginType { get; }
    }
}
