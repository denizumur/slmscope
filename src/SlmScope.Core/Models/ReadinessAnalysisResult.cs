namespace SlmScope.Core.Models;

public enum ConstraintStatus
{
    Satisfied,
    Violated,
    Indeterminate
}

public sealed record ReadinessConstraint(
    string Prerequisite,
    string Dependent,
    ConstraintStatus Status,
    double? GapMs,
    string ReasonCode,
    string Explanation
);

public sealed record ReadinessAnalysisResult(
    IReadOnlyList<ServiceTiming> Services,
    IReadOnlyList<ReadinessConstraint> Constraints
)
{
    public int SatisfiedCount =>
        Constraints.Count(
            item => item.Status == ConstraintStatus.Satisfied
        );

    public int ViolatedCount =>
        Constraints.Count(
            item => item.Status == ConstraintStatus.Violated
        );

    public int IndeterminateCount =>
        Constraints.Count(
            item => item.Status == ConstraintStatus.Indeterminate
        );
}