namespace SlmScope.Core.Models;

public sealed record ServiceTimelineEntry(
    string Component,
    long? Pid,
    double? RelativeStartMs,
    double? RelativeReadyMs,
    double? InitializationDurationMs,
    double? AllPrerequisitesReadyMs,
    double? ObservedGapMs,
    string? LatestReadyPrerequisite,
    string Status
);

public sealed record WeightedDependencyPath(
    IReadOnlyList<string> Components,
    double TotalInitializationMs
);

public sealed record TimingAnalysisResult(
    string Status,
    long? OriginTimestampNs,
    double? ObservedMakespanMs,
    IReadOnlyList<ServiceTimelineEntry> Timeline,
    WeightedDependencyPath? LongestDependencyPath,
    IReadOnlyList<string> Notes
);