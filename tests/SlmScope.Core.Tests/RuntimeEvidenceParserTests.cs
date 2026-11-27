using SlmScope.Core.Analysis;
using SlmScope.Core.Models;
using Xunit;

namespace SlmScope.Core.Tests;

public sealed class ReadinessAnalyzerTests
{
    private readonly ReadinessAnalyzer _analyzer = new();

    [Fact]
    public void Analyze_ReadyBeforeDependentStart_ReturnsSatisfied()
    {
        var result = Analyze(
            Timing("database", 1, 1000000000, 2000000000),
            Timing("backend", 2, 2100000000, 3000000000)
        );

        var constraint = Assert.Single(result.Constraints);

        Assert.Equal(
            ConstraintStatus.Satisfied,
            constraint.Status
        );

        Assert.Equal(100.0, constraint.GapMs!.Value);
        Assert.Equal(1, result.SatisfiedCount);
        Assert.Equal(0, result.ViolatedCount);
    }

    [Fact]
    public void Analyze_SyntheticEarlyStart_ReturnsViolated()
    {
        var result = Analyze(
            Timing("database", 1, 1000000000, 2000000000),
            Timing("backend", 2, 1500000000, 2500000000)
        );

        var constraint = Assert.Single(result.Constraints);

        Assert.Equal(
            ConstraintStatus.Violated,
            constraint.Status
        );

        Assert.Equal(-500.0, constraint.GapMs!.Value);

        Assert.Equal(
            "STARTED_BEFORE_READINESS",
            constraint.ReasonCode
        );

        Assert.Equal(1, result.ViolatedCount);
    }

    [Fact]
    public void Analyze_EqualTimestamps_ReturnsSatisfied()
    {
        var result = Analyze(
            Timing("database", 1, 1000000000, 2000000000),
            Timing("backend", 2, 2000000000, 3000000000)
        );

        var constraint = Assert.Single(result.Constraints);

        Assert.Equal(
            ConstraintStatus.Satisfied,
            constraint.Status
        );

        Assert.Equal(0.0, constraint.GapMs!.Value);
    }

    [Fact]
    public void Analyze_MissingPrerequisite_ReturnsIndeterminate()
    {
        var result = Analyze(
            Timing("backend", 2, 2000000000, 3000000000)
        );

        var constraint = Assert.Single(result.Constraints);

        Assert.Equal(
            ConstraintStatus.Indeterminate,
            constraint.Status
        );

        Assert.Equal(
            "MISSING_PREREQUISITE",
            constraint.ReasonCode
        );

        Assert.Null(constraint.GapMs);
    }

    [Fact]
    public void Analyze_MissingDependent_ReturnsIndeterminate()
    {
        var result = Analyze(
            Timing("database", 1, 1000000000, 2000000000)
        );

        var constraint = Assert.Single(result.Constraints);

        Assert.Equal(
            ConstraintStatus.Indeterminate,
            constraint.Status
        );

        Assert.Equal(
            "MISSING_DEPENDENT",
            constraint.ReasonCode
        );
    }

    [Fact]
    public void Analyze_MissingReadyTimestamp_ReturnsIndeterminate()
    {
        var result = Analyze(
            Timing("database", 1, 1000000000, null),
            Timing("backend", 2, 2000000000, 3000000000)
        );

        var constraint = Assert.Single(result.Constraints);

        Assert.Equal(
            ConstraintStatus.Indeterminate,
            constraint.Status
        );

        Assert.Equal(
            "MISSING_TIMESTAMP",
            constraint.ReasonCode
        );
    }

    [Fact]
    public void Analyze_MultipleInstances_ReturnsIndeterminate()
    {
        var result = Analyze(
            Timing("database", 1, 1000000000, 2000000000),
            Timing("database", 2, 3000000000, 4000000000),
            Timing("backend", 3, 5000000000, 6000000000)
        );

        var constraint = Assert.Single(result.Constraints);

        Assert.Equal(
            ConstraintStatus.Indeterminate,
            constraint.Status
        );

        Assert.Equal(
            "AMBIGUOUS_INSTANCE",
            constraint.ReasonCode
        );

        Assert.Equal(1, result.IndeterminateCount);
    }

    private ReadinessAnalysisResult Analyze(
        params ServiceTiming[] services)
    {
        var configuration = new SlmConfiguration(
        [
            new SlmComponent(
                "database",
                "/example/database",
                [],
                null,
                null
            ),

            new SlmComponent(
                "backend",
                "/example/backend",
                [
                    new SlmDependency("database", null)
                ],
                null,
                null
            )
        ]);

        var evidence = new RuntimeEvidence(
            [],
            services
        );

        return _analyzer.Analyze(
            configuration,
            evidence
        );
    }

    private static ServiceTiming Timing(
        string component,
        long pid,
        long? startedAtNs,
        long? readyAtNs)
    {
        return new ServiceTiming(
            component,
            pid,
            startedAtNs,
            readyAtNs
        );
    }
}