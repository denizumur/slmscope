using SlmScope.Core.Models;

namespace SlmScope.Core.Analysis;

public sealed class WhatIfAnalyzer
{
    public WhatIfAnalysisResult Analyze(
        SlmConfiguration configuration,
        TimingAnalysisResult timing,
        WhatIfScenario scenario)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(timing);
        ArgumentNullException.ThrowIfNull(scenario);

        ArgumentException.ThrowIfNullOrWhiteSpace(
            scenario.Component
        );

        if (!double.IsFinite(scenario.InitializationMs) ||
            scenario.InitializationMs < 0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(scenario),
                "Initialization duration must be finite and nonnegative."
            );
        }

        var assumptions = new List<string>
        {
            "This is a hypothetical model, not a runtime measurement.",
            "Only the selected component initialization duration changes.",
            "Other measured initialization durations remain constant.",
            "Observed prerequisite gaps remain constant.",
            "Root component start offsets remain unchanged.",
            "All modeled dependencies require application readiness.",
            "Resource contention and scheduling changes are not modeled.",
            "The prediction does not establish real-time guarantees."
        };

        var graph = new SlmGraphAnalyzer()
            .Analyze(configuration);

        if (!graph.IsValid)
        {
            return Unavailable(
                "InvalidGraph",
                scenario,
                timing,
                assumptions
            );
        }

        var components = configuration.Components
            .ToDictionary(
                component => component.Name,
                StringComparer.Ordinal
            );

        if (!components.ContainsKey(scenario.Component))
        {
            throw new ArgumentException(
                $"Unknown component '{scenario.Component}'.",
                nameof(scenario)
            );
        }

        if (timing.Status != "Complete" ||
            !timing.ObservedMakespanMs.HasValue)
        {
            return Unavailable(
                "InsufficientEvidence",
                scenario,
                timing,
                assumptions
            );
        }

        var observed = timing.Timeline
            .ToDictionary(
                item => item.Component,
                StringComparer.Ordinal
            );

        foreach (var component in configuration.Components)
        {
            if (!observed.TryGetValue(
                    component.Name,
                    out var entry) ||
                !entry.InitializationDurationMs.HasValue ||
                !entry.RelativeStartMs.HasValue)
            {
                return Unavailable(
                    "InsufficientEvidence",
                    scenario,
                    timing,
                    assumptions
                );
            }

            if (component.Dependencies.Count > 0 &&
                (!entry.ObservedGapMs.HasValue ||
                  entry.ObservedGapMs.Value < 0))
            {
                return Unavailable(
                    "UnsupportedReadinessModel",
                    scenario,
                    timing,
                    assumptions
                );
            }
        }

        var baseline = Simulate(
            graph.StartupOrder,
            components,
            observed,
            null
        );

        var prediction = Simulate(
            graph.StartupOrder,
            components,
            observed,
            scenario
        );

        var baselineMakespan = baseline.Max(
            item => item.PredictedReadyMs
        );

        var predictedMakespan = prediction.Max(
            item => item.PredictedReadyMs
        );

        var reduction =
            baselineMakespan - predictedMakespan;

        double? reductionPercent = baselineMakespan > 0
            ? reduction / baselineMakespan * 100.0
            : null;

        return new WhatIfAnalysisResult(
            "Predicted",
            scenario,
            timing.ObservedMakespanMs,
            baselineMakespan,
            predictedMakespan,
            reduction,
            reductionPercent,
            prediction,
            assumptions
        );
    }

    private static IReadOnlyList<PredictedServiceTiming> Simulate(
        IReadOnlyList<string> startupOrder,
        Dictionary<string, SlmComponent> components,
        Dictionary<string, ServiceTimelineEntry> observed,
        WhatIfScenario? scenario)
    {
        var simulated =
            new Dictionary<string, PredictedServiceTiming>(
                StringComparer.Ordinal
            );

        foreach (var name in startupOrder)
        {
            var component = components[name];

            var original = observed[name];

            var isModified =
                scenario is not null &&
                scenario.Component == name;

            var duration = isModified
                ? scenario!.InitializationMs
                : original.InitializationDurationMs!.Value;

            double start;

            var gap = 0.0;

            if (component.Dependencies.Count == 0)
            {
                start = original.RelativeStartMs!.Value;
            }
            else
            {
                var latestPrerequisiteReady =
                    component.Dependencies.Max(
                        dependency =>
                            simulated[
                                dependency.ComponentName
                            ].PredictedReadyMs
                    );

                gap = original.ObservedGapMs!.Value;

                start = latestPrerequisiteReady + gap;
            }

            simulated[name] = new PredictedServiceTiming(
                name,
                start,
                start + duration,
                duration,
                gap,
                isModified
            );
        }

        return startupOrder
            .Select(name => simulated[name])
            .ToArray();
    }

    private static WhatIfAnalysisResult Unavailable(
        string status,
        WhatIfScenario scenario,
        TimingAnalysisResult timing,
        IReadOnlyList<string> assumptions)
    {
        return new WhatIfAnalysisResult(
            status,
            scenario,
            timing.ObservedMakespanMs,
            null,
            null,
            null,
            null,
            [],
            assumptions
        );
    }
}