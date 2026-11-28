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

    [Fact]
    public void Analyze_MissingProvenance_ReturnsIndeterminate()
    {
        var evidence = new RuntimeEvidence(
            [],
            [
                Timing("database", 1, 1000000000, 2000000000),
                Timing("backend", 2, 2100000000, 3000000000)
            ],
            null
        );

        var result = _analyzer.Analyze(
            CreateConfiguration(),
            evidence
        );

        var constraint = Assert.Single(result.Constraints);

        Assert.Equal(
            ConstraintStatus.Indeterminate,
            constraint.Status
        );

        Assert.Equal(
            "UNVERIFIED_PROVENANCE",
            constraint.ReasonCode
        );

        Assert.Null(constraint.GapMs);
        Assert.Equal(0, result.SatisfiedCount);
    }

    [Fact]
    public void Analyze_LegacyProvenance_ReturnsIndeterminate()
    {
        var evidence = new RuntimeEvidence(
            [],
            [
                Timing("database", 1, 1000000000, 2000000000),
                Timing("backend", 2, 2100000000, 3000000000)
            ],
            new EvidenceProvenance(
                null,
                null,
                null,
                "CLOCK_MONOTONIC",
                "LegacyUnverified"
            )
        );

        var result = _analyzer.Analyze(
            CreateConfiguration(),
            evidence
        );

        var constraint = Assert.Single(result.Constraints);

        Assert.Equal(
            ConstraintStatus.Indeterminate,
            constraint.Status
        );

        Assert.Equal(
            "UNVERIFIED_PROVENANCE",
            constraint.ReasonCode
        );

        Assert.Null(constraint.GapMs);
    }

    private ReadinessAnalysisResult Analyze(
        params ServiceTiming[] services)
    {
        var evidence = new RuntimeEvidence(
            [],
            services,
            new EvidenceProvenance(
                "1.1",
                "2013ddda-b718-4aca-8f27-9acb6472a58d",
                "synthetic-fixture",
                "CLOCK_MONOTONIC",
                "MetadataConsistent"
            )
        );

        return _analyzer.Analyze(
            CreateConfiguration(),
            evidence
        );
    }

    private static SlmConfiguration CreateConfiguration()
    {
        return new SlmConfiguration(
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