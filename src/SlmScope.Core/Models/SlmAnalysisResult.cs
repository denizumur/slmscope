namespace SlmScope.Core.Models;

public sealed record SlmAnalysisResult(
    int ComponentCount,
    int DependencyCount,
    IReadOnlyList<SlmDiagnostic> Diagnostics,
    IReadOnlyList<string> StartupOrder
)
{
    public bool IsValid =>
        Diagnostics.All(d => d.Severity != DiagnosticSeverity.Error);
}

public sealed record SlmDiagnostic(
    string Code,
    DiagnosticSeverity Severity,
    string Message
);

public enum DiagnosticSeverity
{
    Info,
    Warning,
    Error
}