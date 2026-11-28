using SlmScope.Core.Analysis;
using SlmScope.Core.Models;
using Xunit;

namespace SlmScope.Core.Tests;

public sealed class ObservedTimingAnalyzerTests
{
    private readonly ObservedTimingAnalyzer _analyzer = new();

    [Fact]
    public void Analyze_SequentialServices_CalculatesTimeline()
    {
        var configuration = new SlmConfiguration(
        [
            Component("database"),
            Component("backend", "database"),
            Component("frontend", "backend")
        ]);

        var evidence = Evidence(
            Timing("database", 0, 1500),
            Timing("backend", 1600, 2400),
            Timing("frontend", 2450, 2650)
        );

        var result = _analyzer.Analyze(configuration, evidence);

        Assert.Equal("Complete", result.Status);
        Assert.Equal(2650.0, result.ObservedMakespanMs);

        Assert.NotNull(result.LongestDependencyPath);

        Assert.Equal(
            2500.0,
            result.LongestDependencyPath.TotalInitializationMs
        );

        var backend = Assert.Single(
            result.Timeline,
            item => item.Component == "backend"
        );

        Assert.Equal(1600.0, backend.RelativeStartMs);
        Assert.Equal(2400.0, backend.RelativeReadyMs);
        Assert.Equal(100.0, backend.ObservedGapMs);
        Assert.Equal("database", backend.LatestReadyPrerequisite);
    }

    [Fact]
    public void Analyze_ParallelDependencies_SelectsLongestPath()
    {
        var configuration = new SlmConfiguration(
        [
            Component("database"),
            Component("cache"),
            Component("backend", "database", "cache")
        ]);

        var evidence = Evidence(
            Timing("database", 0, 1500),
            Timing("cache", 0, 300),
            Timing("backend", 1600, 2400)
        );

        var result = _analyzer.Analyze(configuration, evidence);

        Assert.NotNull(result.LongestDependencyPath);

        Assert.Equal(
            new[] { "database", "backend" },
            result.LongestDependencyPath.Components
        );

        Assert.Equal(
            2300.0,
            result.LongestDependencyPath.TotalInitializationMs
        );

        Assert.Equal(2400.0, result.ObservedMakespanMs);
    }

    [Fact]
    public void Analyze_MissingTiming_ReturnsPartialResult()
    {
        var configuration = new SlmConfiguration(
        [
            Component("database"),
            Component("backend", "database")
        ]);

        var evidence = Evidence(
            Timing("backend", 1600, 2400)
        );

        var result = _analyzer.Analyze(configuration, evidence);

        Assert.Equal("Partial", result.Status);

        Assert.Null(result.ObservedMakespanMs);
        Assert.Null(result.LongestDependencyPath);

        var backend = Assert.Single(
            result.Timeline,
            item => item.Component == "backend"
        );

        Assert.Equal(
            "IncompletePrerequisiteEvidence",
            backend.Status
        );

        Assert.Null(backend.ObservedGapMs);
    }

    [Fact]
    public void Analyze_SyntheticEarlyStart_PreservesNegativeGap()
    {
        var configuration = new SlmConfiguration(
        [
            Component("database"),
            Component("backend", "database")
        ]);

        var evidence = Evidence(
            Timing("database", 0, 1500),
            Timing("backend", 1000, 1800)
        );

        var result = _analyzer.Analyze(configuration, evidence);

        var backend = Assert.Single(
            result.Timeline,
            item => item.Component == "backend"
        );

        Assert.Equal(-500.0, backend.ObservedGapMs);

        Assert.Equal(
            "StartedBeforeReadiness",
            backend.Status
        );
    }

    [Fact]
    public void Analyze_UnverifiedEvidence_ReturnsUnavailable()
    {
        var configuration = new SlmConfiguration(
        [
            Component("database")
        ]);

        var evidence = new RuntimeEvidence(
            [],
            [Timing("database", 0, 1500)]
        );

        var result = _analyzer.Analyze(configuration, evidence);

        Assert.Equal("UnverifiedEvidence", result.Status);
        Assert.Empty(result.Timeline);
        Assert.Null(result.ObservedMakespanMs);
        Assert.Null(result.LongestDependencyPath);
    }

    private static SlmComponent Component(
        string name,
        params string[] dependencies)
    {
        return new SlmComponent(
            name,
            $"/example/{name}",
            dependencies.Select(
                dependency => new SlmDependency(dependency, null)
            ).ToArray(),
            null,
            null
        );
    }

    private static ServiceTiming Timing(
        string component,
        long startedMs,
        long readyMs)
    {
        const long origin = 1000000000;

        return new ServiceTiming(
            component,
            100,
            origin + startedMs * 1000000,
            origin + readyMs * 1000000
        );
    }

    private static RuntimeEvidence Evidence(
        params ServiceTiming[] services)
    {
        return new RuntimeEvidence(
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
    }
}