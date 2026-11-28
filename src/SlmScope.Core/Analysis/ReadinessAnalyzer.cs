using SlmScope.Core.Models;

namespace SlmScope.Core.Analysis;

public sealed class ReadinessAnalyzer
{
    public ReadinessAnalysisResult Analyze(
        SlmConfiguration configuration,
        RuntimeEvidence evidence)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(evidence);

        var services = evidence.Services
            .GroupBy(
                service => service.Component,
                StringComparer.Ordinal
            )
            .ToDictionary(
                group => group.Key,
                group => group.ToArray(),
                StringComparer.Ordinal
            );

        var constraints = new List<ReadinessConstraint>();

        var provenanceIsConsistent =
            evidence.Provenance?.IsConsistent == true;

        foreach (var component in configuration.Components)
        {
            foreach (var dependency in component.Dependencies)
            {
                ReadinessConstraint constraint;

                if (!provenanceIsConsistent)
                {
                    constraint = Indeterminate(
                        dependency.ComponentName,
                        component.Name,
                        "UNVERIFIED_PROVENANCE",
                        "A common run identity could not be established."
                    );
                }
                else
                {
                    constraint = EvaluateConstraint(
                        dependency.ComponentName,
                        component.Name,
                        services
                    );
                }

                constraints.Add(constraint);
            }
        }

        return new ReadinessAnalysisResult(
            evidence.Services,
            constraints
        );
    }

    private static ReadinessConstraint EvaluateConstraint(
        string prerequisite,
        string dependent,
        Dictionary<string, ServiceTiming[]> services)
    {
        if (!services.TryGetValue(
                prerequisite,
                out var prerequisiteInstances))
        {
            return Indeterminate(
                prerequisite,
                dependent,
                "MISSING_PREREQUISITE",
                "No runtime evidence for the prerequisite."
            );
        }

        if (!services.TryGetValue(
                dependent,
                out var dependentInstances))
        {
            return Indeterminate(
                prerequisite,
                dependent,
                "MISSING_DEPENDENT",
                "No runtime evidence for the dependent."
            );
        }

        if (prerequisiteInstances.Length != 1 ||
            dependentInstances.Length != 1)
        {
            return Indeterminate(
                prerequisite,
                dependent,
                "AMBIGUOUS_INSTANCE",
                "Multiple process instances were observed."
            );
        }

        var prerequisiteTiming = prerequisiteInstances[0];

        var dependentTiming = dependentInstances[0];

        if (!prerequisiteTiming.IsComplete ||
            !dependentTiming.StartedAtNs.HasValue)
        {
            return Indeterminate(
                prerequisite,
                dependent,
                "MISSING_TIMESTAMP",
                "Required lifecycle timestamps are incomplete."
            );
        }

        var gapNs =
            dependentTiming.StartedAtNs.Value -
            prerequisiteTiming.ReadyAtNs!.Value;

        var gapMs = gapNs / 1_000_000.0;

        if (gapNs >= 0)
        {
            return new ReadinessConstraint(
                prerequisite,
                dependent,
                ConstraintStatus.Satisfied,
                gapMs,
                "PREREQUISITE_READY",
                "The dependent started after the prerequisite " +
                "reported readiness."
            );
        }

        return new ReadinessConstraint(
            prerequisite,
            dependent,
            ConstraintStatus.Violated,
            gapMs,
            "STARTED_BEFORE_READINESS",
            "The dependent started before the prerequisite " +
            "reported readiness."
        );
    }

    private static ReadinessConstraint Indeterminate(
        string prerequisite,
        string dependent,
        string reasonCode,
        string explanation)
    {
        return new ReadinessConstraint(
            prerequisite,
            dependent,
            ConstraintStatus.Indeterminate,
            null,
            reasonCode,
            explanation
        );
    }
}