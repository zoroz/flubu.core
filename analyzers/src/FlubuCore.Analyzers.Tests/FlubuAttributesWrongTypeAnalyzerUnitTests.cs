using FlubuClore.Analyzer;
using FlubuCore.Analyzers.Tests.Scripts;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using TestHelper;
using Xunit;

namespace FlubuCore.Analyzers.Tests
{
    public class FlubuAttributesWrongTypeAnalyzerUnitTests : DiagnosticVerifier
    {
        [Fact]
        public void CorrectPropertyTypesReportNothing()
        {
            VerifyCSharpDiagnostic(FlubuAttributesWrongTypeAnalyzerScripts.CorrectTypesScript);
        }

        [Fact]
        public void WrongPropertyTypesAreReported()
        {
            VerifyCSharpDiagnostic(
                FlubuAttributesWrongTypeAnalyzerScripts.WrongTypesScript,
                Expected("SolutionFileNameAttribute", "string", 42, 20),
                Expected("GitVersionAttribute", "GitVersion", 45, 29),
                Expected("VsSolutionAttribute", "VSSolution", 48, 23));
        }

        protected override DiagnosticAnalyzer GetCSharpDiagnosticAnalyzer()
        {
            return new FlubuAttributesWrongTypeAnalyzer();
        }

        private static DiagnosticResult Expected(string attribute, string type, int line, int column)
        {
            return new DiagnosticResult
            {
                Id = FlubuAttributesWrongTypeAnalyzer.DiagnosticId,
                Message = $"Property type in combination with attribute '{attribute}' should be of type '{type}'.",
                Severity = DiagnosticSeverity.Error,
                Locations = new[] { new DiagnosticResultLocation("Test0.cs", line, column) },
            };
        }
    }
}
