using System;

namespace FlubuCore.Analyzers.Tests.Scripts
{
    public static class FlubuAttributesWrongTypeAnalyzerScripts
    {
        private const string Stubs = @"using System;

namespace FlubuCore.Tasks.Versioning
{
    public class BuildVersion { }

    public class GitVersion { }
}

namespace FlubuCore.Tasks.Solution.VSSolutionBrowsing
{
    public class VSSolution { }
}

namespace FlubuCore.Context.Attributes.BuildProperties
{
    public class ProductIdAttribute : Attribute { }
    public class SolutionFileNameAttribute : Attribute { }
    public class BuildConfigurationAttribute : Attribute { }
    public class BuildDirAttribute : Attribute { }
    public class BuildVersionAttribute : Attribute { }
    public class VsSolutionAttribute : Attribute { }
}

namespace FlubuCore.Tasks.Attributes
{
    public class FetchBuildVersionFromFileAttribute : Attribute { }
    public class GitVersionAttribute : Attribute { }
    public class LoadSolutionAttribute : Attribute { }
}
";

        public const string CorrectTypesScript = Stubs + @"
namespace BuildScript
{
    using FlubuCore.Context.Attributes.BuildProperties;
    using FlubuCore.Tasks.Attributes;
    using FlubuCore.Tasks.Solution.VSSolutionBrowsing;
    using FlubuCore.Tasks.Versioning;

    public class BuildScript
    {
        [ProductId]
        public string ProductId { get; set; }

        [SolutionFileName]
        public string SolutionFileName { get; set; }

        [BuildConfiguration]
        public string BuildConfiguration { get; set; }

        [BuildDir]
        public string BuildDir { get; set; }

        [BuildVersion]
        public BuildVersion BuildVersion { get; set; }

        [FetchBuildVersionFromFile]
        public BuildVersion FetchedVersion { get; set; }

        [GitVersion]
        public GitVersion GitVersion { get; set; }

        [VsSolution]
        public VSSolution Solution { get; set; }

        [LoadSolution]
        public VSSolution LoadedSolution { get; set; }
    }
}";

        public const string WrongTypesScript = Stubs + @"
namespace BuildScript
{
    using FlubuCore.Context.Attributes.BuildProperties;
    using FlubuCore.Tasks.Attributes;
    using FlubuCore.Tasks.Solution.VSSolutionBrowsing;
    using FlubuCore.Tasks.Versioning;

    public class BuildScript
    {
        [SolutionFileName]
        public int SolutionFileName { get; set; }

        [GitVersion]
        public BuildVersion GitVersion { get; set; }

        [VsSolution]
        public string Solution { get; set; }
    }
}";
    }
}
