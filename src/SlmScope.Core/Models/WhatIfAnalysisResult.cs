namespace SlmScope.Core.Models;

public sealed record WhatIfScenario(
    string Component,
    double InitializationMs
);

public sealed record PredictedServiceTiming(
    string Component,
    double PredictedStartMs,
    double PredictedReadyMs,
    double InitializationMs,
    double ObservedGapAssumptionMs,
    bool IsModified
);

public sealed record WhatIfAnalysisResult(
    string Status,
    WhatIfScenario Scenario,
    double? ObservedMakespanMs,
    double? BaselineModelMakespanMs,
    double? PredictedMakespanMs,
    double? EstimatedReductionMs,
    double? EstimatedReductionPercent,
    IReadOnlyList<PredictedServiceTiming> Timeline,
    IReadOnlyList<string> Assumptions
);