using System;
using System.Runtime.InteropServices;

namespace FlubuCore.Infrastructure
{
    /// <summary>
    /// Information about the runtime FlubuCore runs on. FlubuCore is a single netstandard2.0 assembly, so code that
    /// differs between the .NET Framework runner (flubu.exe) and .NET (the dotnet tool) checks this at runtime.
    /// </summary>
    internal static class FlubuRuntime
    {
        /// <summary>
        /// Gets a value indicating whether FlubuCore runs on .NET Framework (the flubu.exe runner).
        /// </summary>
        public static bool IsNetFramework { get; } =
            RuntimeInformation.FrameworkDescription.StartsWith(".NET Framework", StringComparison.OrdinalIgnoreCase);
    }
}
