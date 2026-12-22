using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace FlubuClore.Analyzer
{
    [DiagnosticAnalyzer(LanguageNames.CSharp)]
    public class FlubuAttributesWrongTypeAnalyzer : DiagnosticAnalyzer
    {
        public const string DiagnosticId = "FlubuCore_BuildPropertyAttribute_001";

        private const string Category = "WrongType";

        private const string BuildVersionType = "FlubuCore.Tasks.Versioning.BuildVersion";

        private const string GitVersionType = "FlubuCore.Tasks.Versioning.GitVersion";

        private const string VsSolutionType = "FlubuCore.Tasks.Solution.VSSolutionBrowsing.VSSolution";

        private static readonly LocalizableString WrongPropertyTypeTitle = "Wrong property type";

        private static readonly LocalizableString WrongPropertyTypeMessageFormat =
            "Property type in combination with attribute '{0}' should be of type '{1}'";

        private static readonly LocalizableString WrongPropertyTypeDescription =
            "Wrong property type in combination with attribute.";

        private static readonly DiagnosticDescriptor _wrongPropertyType = new DiagnosticDescriptor(DiagnosticId,
            WrongPropertyTypeTitle, WrongPropertyTypeMessageFormat, Category, DiagnosticSeverity.Error,
            isEnabledByDefault: true, description: WrongPropertyTypeDescription);

        /// <summary>
        /// Attribute name (without the Attribute suffix) -> the property type FlubuCore requires for it at runtime
        /// (see BuildPropertiesSession.ValidateBuildPropertyType and ScriptProperties).
        /// </summary>
        private static readonly Dictionary<string, string> RequiredTypes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            { "ProductId", "string" },
            { "SolutionFileName", "string" },
            { "BuildConfiguration", "string" },
            { "BuildDir", "string" },
            { "BuildVersion", BuildVersionType },
            { "FetchBuildVersionFromFile", BuildVersionType },
            { "GitVersion", GitVersionType },
            { "VsSolution", VsSolutionType },
            { "LoadSolution", VsSolutionType },
        };

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics
        {
            get { return ImmutableArray.Create(_wrongPropertyType); }
        }

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterSymbolAction(AnalyzeSymbol, SymbolKind.Property);
        }

        private static void AnalyzeSymbol(SymbolAnalysisContext context)
        {
            var propertySymbol = (IPropertySymbol)context.Symbol;
            foreach (var attribute in propertySymbol.GetAttributes())
            {
                var attributeName = attribute.AttributeClass?.Name;
                if (string.IsNullOrEmpty(attributeName))
                {
                    continue;
                }

                if (attributeName.EndsWith("Attribute", StringComparison.Ordinal))
                {
                    attributeName = attributeName.Substring(0, attributeName.Length - "Attribute".Length);
                }

                if (!RequiredTypes.TryGetValue(attributeName, out var requiredType))
                {
                    continue;
                }

                if (HasType(propertySymbol.Type, requiredType))
                {
                    continue;
                }

                var displayName = requiredType.Substring(requiredType.LastIndexOf('.') + 1);
                var diagnostic = Diagnostic.Create(_wrongPropertyType, propertySymbol.Locations[0], attribute.AttributeClass.Name, displayName);
                context.ReportDiagnostic(diagnostic);
            }
        }

        private static bool HasType(ITypeSymbol type, string requiredType)
        {
            if (requiredType == "string")
            {
                return type.SpecialType == SpecialType.System_String;
            }

            return type.ToDisplayString() == requiredType;
        }
    }
}
