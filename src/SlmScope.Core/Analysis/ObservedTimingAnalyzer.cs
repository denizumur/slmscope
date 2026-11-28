using SlmScope.Core.Models;

namespace SlmScope.Core.Analysis;

public sealed class ObservedTimingAnalyzer
{
    public TimingAnalysisResult Analyze(
        SlmConfiguration configuration,
        RuntimeEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(evidence);

        var notes = new List<string>
        {
            "Timings represent observed application lifecycle events.",
            "Observed gaps are not exclusively attributable to SLM.",
            "Virtual machine timings are not real-time guarantees."
        };

        var graph = new SlmGraphAnalyzer()
            .Analyze(configuration);

        if (!graph.IsValid)
        {
            return Unavailable(
                "InvalidGraph",
                notes
            );
        }

        if (evidence.Provenance?.IsConsistent != true)
        {
            return Unavailable(
                "UnverifiedEvidence",
                notes
            );
        }

        var components = configuration.Components
            .ToDictionary(
                item => item.Name,
                StringComparer.Ordinal
            );

        var instances = evidence.Services
            .GroupBy(
                item => item.Component,
                StringComparer.Ordinal
            )
            .ToDictionary(
                group => group.Key,
                group => group.ToArray(),
                StringComparer.Ordinal
            );

        var timings = new Dictionary<string, ServiceTiming>(
            StringComparer.Ordinal
        );

        foreach (var component in configuration.Components)
        {
            if (instances.TryGetValue(
                    component.Name,
                    out var matches) &&
                matches.Length == 1 &&
                matches[0].IsComplete)
            {
                timings.Add(
                    component.Name,
                    matches[0]
                );
            }
        }

        if (timings.Count == 0)
        {
            return Unavailable(
                "InsufficientEvidence",
                notes
            );
        }

        var origin = timings.Values.Min(
            item => item.StartedAtNs!.Value
        );

        var timeline = new List<ServiceTimelineEntry>();

        foreach (var name in graph.StartupOrder)
        {
            var component = components[name];

            if (!timings.TryGetValue(name, out var timing))
            {
                timeline.Add(new ServiceTimelineEntry(
                    name,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    null,
                    "MissingOrAmbiguousTiming"
                ));

                continue;
            }

            double? prerequisitesReadyMs = null;
            double? observedGapMs = null;

            string? latestPrerequisite = null;

            var status = component.Dependencies.Count == 0
                ? "RootComponent"
                : "Complete";

            if (component.Dependencies.Count > 0)
            {
                var dependencies = component.Dependencies
                    .Select(item => item.ComponentName)
                    .ToArray();

                if (dependencies.All(timings.ContainsKey))
                {
                    latestPrerequisite = dependencies
                        .OrderByDescending(dependency =>
                            timings[dependency].ReadyAtNs!.Value
                        )
                        .ThenBy(
                            dependency => dependency,
                            StringComparer.Ordinal
                        )
                        .First();

                    var latestReadyNs =
                        timings[latestPrerequisite]
                            .ReadyAtNs!.Value;

                    prerequisitesReadyMs = ToMilliseconds(
                        latestReadyNs - origin
                    );

                    observedGapMs = ToMilliseconds(
                        timing.StartedAtNs!.Value - latestReadyNs
                    );

                    if (observedGapMs < 0)
                    {
                        status = "StartedBeforeReadiness";
                    }
                }
                else
                {
                    status = "IncompletePrerequisiteEvidence";
                }
            }

            timeline.Add(new ServiceTimelineEntry(
                name,
                timing.Pid,
                ToMilliseconds(
                    timing.StartedAtNs!.Value - origin
                ),
                ToMilliseconds(
                    timing.ReadyAtNs!.Value - origin
                ),
                timing.StartupDurationMs,
                prerequisitesReadyMs,
                observedGapMs,
                latestPrerequisite,
                status
            ));
        }

        var allTimingsAvailable =
            timings.Count == configuration.Components.Count;

        double? observedMakespanMs = null;

        WeightedDependencyPath? longestPath = null;

        if (allTimingsAvailable)
        {
            var lastReady = timings.Values.Max(
                item => item.ReadyAtNs!.Value
            );

            observedMakespanMs = ToMilliseconds(
                lastReady - origin
            );

            longestPath = CalculateLongestPath(
                graph.StartupOrder,
                components,
                timings
            );
        }
        else
        {
            notes.Add(
                "At least one configured component has missing " +
                "or ambiguous timing evidence."
            );

            notes.Add(
                "Full makespan and weighted dependency path " +
                "cannot be established."
            );
        }

        return new TimingAnalysisResult(
            allTimingsAvailable ? "Complete" : "Partial",
            origin,
            observedMakespanMs,
            timeline,
            longestPath,
            notes
        );
    }

    private static WeightedDependencyPath CalculateLongestPath(
        IReadOnlyList<string> startupOrder,
        Dictionary<string, SlmComponent> components,
        Dictionary<string, ServiceTiming> timings)
    {
        var paths =
            new Dictionary<string, WeightedDependencyPath>(
                StringComparer.Ordinal
            );

        foreach (var name in startupOrder)
        {
            var component = components[name];

            var duration =
                timings[name].StartupDurationMs!.Value;

            if (component.Dependencies.Count == 0)
            {
                paths[name] = new WeightedDependencyPath(
                    [name],
                    duration
                );

                continue;
            }

            var longestPrerequisitePath = component.Dependencies
                .Select(dependency =>
                    paths[dependency.ComponentName]
                )
                .OrderByDescending(path =>
                    path.TotalInitializationMs
                )
                .ThenBy(
                    path => string.Join("/", path.Components),
                    StringComparer.Ordinal
                )
                .First();

            paths[name] = new WeightedDependencyPath(
                [.. longestPrerequisitePath.Components, name],
                longestPrerequisitePath.TotalInitializationMs +
                duration
            );
        }

        return paths.Values
            .OrderByDescending(path =>
                path.TotalInitializationMs
            )
            .ThenBy(
                path => string.Join("/", path.Components),
                StringComparer.Ordinal
            )
            .First();
    }

    private static TimingAnalysisResult Unavailable(
        string status,
        IReadOnlyList<string> notes)
    {
        return new TimingAnalysisResult(
            status,
            null,
            null,
            [],
            null,
            notes
        );
    }

    private static double ToMilliseconds(long nanoseconds)
    {
        return nanoseconds / 1_000_000.0;
    }
}