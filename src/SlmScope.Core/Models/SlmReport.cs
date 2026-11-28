namespace SlmScope.Core.Models;

public sealed record SlmReport(
    string SchemaVersion,
    string ToolVersion,
    DateTimeOffset GeneratedAtUtc,
    string SourceFile,
    string AnalysisType,
    SlmConfiguration Configuration,
    SlmAnalysisResult Analysis,
    ReadinessAnalysisResult? Readiness = null,
    string? EvidenceSource = null,
    EvidenceProvenance? Provenance = null,
    TimingAnalysisResult? Timing = null,
    WhatIfAnalysisResult? WhatIf = null
);